using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Wypozyczalnia;

public class Baza
{
    public const int LimitWypozyczen = 3;
    public const int DniWypozyczenia = 2;

    private readonly IMongoCollection<BsonDocument> _filmy;
    private readonly IMongoCollection<BsonDocument> _klienci;
    private readonly IMongoCollection<BsonDocument> _wypozyczenia;

    public Baza(string? connectionString = null, string nazwaBazy = "Projekt")
    {
        connectionString ??= Environment.GetEnvironmentVariable("MONGODB_URI") ?? "mongodb://localhost:27017";
        var db = new MongoClient(connectionString).GetDatabase(nazwaBazy);
        _filmy = db.GetCollection<BsonDocument>("filmyProjekt");
        _klienci = db.GetCollection<BsonDocument>("klientProjekt");
        _wypozyczenia = db.GetCollection<BsonDocument>("wypozyczeniaProjekt");
    }



    public List<Film> PobierzFilmy() => _filmy.Find(FilterDefinition<BsonDocument>.Empty).ToList().Select(Film.FromBson).ToList();

    public List<Klient> PobierzKlientow() => _klienci.Find(FilterDefinition<BsonDocument>.Empty).ToList().Select(Klient.FromBson).ToList();

    public List<Wypozyczenie> PobierzWypozyczenia() => _wypozyczenia.Find(FilterDefinition<BsonDocument>.Empty).ToList().Select(Wypozyczenie.FromBson).ToList();

    private static FilterDefinition<BsonDocument> Aktywne => Builders<BsonDocument>.Filter.Eq("faktyczny_zwrot", BsonNull.Value);

    public HashSet<ObjectId> WypozyczoneFilmy() => _wypozyczenia.Find(Aktywne).ToList().Select(d => d["film_id"].AsObjectId).ToHashSet();

    public int LiczbaAktywnychWypozyczen(ObjectId idKlienta) =>
    (int)_wypozyczenia.CountDocuments(
        Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("klient_id", idKlienta), Aktywne));

    public void DodajKlienta(Klient k)
    {
        k.DataRejestracji = DateTime.UtcNow;
        _klienci.InsertOne(k.ToBson());
    }
    public bool UsunKlienta(ObjectId id)
    {
        var wynik = _klienci.DeleteOne(Builders<BsonDocument>.Filter.Eq("_id", id));
        return wynik.DeletedCount > 0;
    }

    public bool AktualizujKlienta(Klient k)
    {
        var wynik = _klienci.UpdateOne(
            Builders<BsonDocument>.Filter.Eq("_id", k.Id),
            Builders<BsonDocument>.Update
                .Set("imie", k.Imie)
                .Set("nazwisko", k.Nazwisko)
                .Set("adres.ulica", k.Ulica)
                .Set("adres.miasto", k.Miasto)
                .Set("telefon", k.Telefon));

        if (wynik.MatchedCount == 0) return false;

        _wypozyczenia.UpdateMany(
            Builders<BsonDocument>.Filter.Eq("klient_id", k.Id),
            Builders<BsonDocument>.Update.Set("klient", new BsonDocument
            {
            { "imie", k.Imie },
            { "nazwisko", k.Nazwisko },
            { "telefon", k.Telefon }
            }));
        return true;
    }

    public string? Wypozycz(Film film, Klient klient, out Wypozyczenie? wynik)
    {
        wynik = null;

        if (WypozyczoneFilmy().Contains(film.Id))
            return $"Film \"{film.Tytul}\" jest obecnie niedostępny (wypożyczony).";

        int aktywne = LiczbaAktywnychWypozyczen(klient.Id);
        if (aktywne >= LimitWypozyczen)
            return $"Klient {klient.PelneImie} osiągnął limit {LimitWypozyczen} wypożyczeń.";

        var teraz = DateTime.UtcNow;
        wynik = new Wypozyczenie
        {
            IdKlienta = klient.Id,
            IdFilmu = film.Id,
            DataWypozyczenia = teraz,
            DataPlanowanegoZwrotu = teraz.AddDays(DniWypozyczenia)
        };


        _wypozyczenia.InsertOne(new BsonDocument
{
    { "klient_id", klient.Id },
    { "klient", new BsonDocument
        {
            { "imie", klient.Imie },
            { "nazwisko", klient.Nazwisko },
            { "telefon", klient.Telefon }
        }
    },
    { "film_id", film.Id },
    { "tytul_filmu", film.Tytul },
    { "data_wypozyczenia", new BsonDateTime(wynik.DataWypozyczenia) },
    { "planowany_zwrot", new BsonDateTime(wynik.DataPlanowanegoZwrotu) },
    { "faktyczny_zwrot", BsonNull.Value }
});
        return null;
    }


    public bool Zwroc(ObjectId idWypozyczenia)
    {
        var filtr = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", idWypozyczenia), Aktywne);
        var wynik = _wypozyczenia.UpdateOne(filtr,
            Builders<BsonDocument>.Update.Set("faktyczny_zwrot", new BsonDateTime(DateTime.UtcNow)));
        return wynik.ModifiedCount > 0;
    }


    public void DodajFilm(Film f) => _filmy.InsertOne(f.ToBson());

    public bool AktualizujFilm(Film f)
    {
        var wynik = _filmy.UpdateOne(
            Builders<BsonDocument>.Filter.Eq("_id", f.Id),
            Builders<BsonDocument>.Update
                .Set("tytul", f.Tytul)
                .Set("rezyser", f.RezyserBson)
                .Set("gatunek", f.GatunekBson)
                .Set("czas", f.CzasTrwania)
                .Set("aktorzy", new BsonArray(f.Aktorzy))
                .Set("ocena", f.Ocena)
                .Set("opis", f.Opis));

        if (wynik.MatchedCount == 0) return false;

        _wypozyczenia.UpdateMany(
            Builders<BsonDocument>.Filter.Eq("film_id", f.Id),
            Builders<BsonDocument>.Update.Set("tytul_filmu", f.Tytul));
        return true;
    }

    public bool UsunFilm(ObjectId id) =>
        _filmy.DeleteOne(Builders<BsonDocument>.Filter.Eq("_id", id)).DeletedCount > 0;
}
