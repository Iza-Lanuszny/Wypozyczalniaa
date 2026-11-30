using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Wypozyczalnia;

public class Film
{
    public ObjectId Id { get; set; }
    public string Tytul { get; set; }
    public List<string> Rezyserzy { get; set; } = new();
    public List<string> Gatunki { get; set; } = new();
    public int CzasTrwania { get; set; }
    public List<string> Aktorzy { get; set; } = new();
    public double Ocena { get; set; }
    public string Opis { get; set; } = "";

    public string RezyserTekst => string.Join(", ", Rezyserzy);
    public string GatunekTekst => string.Join(", ", Gatunki);
    public BsonValue RezyserBson =>
    Rezyserzy.Count == 1 ? (BsonValue)Rezyserzy[0] : new BsonArray(Rezyserzy);
    public BsonValue GatunekBson =>
        Gatunki.Count == 1 ? (BsonValue)Gatunki[0] : new BsonArray(Gatunki);

    public BsonDocument ToBson() => new()
{
    { "tytul", Tytul },
    { "rezyser", RezyserBson },
    { "gatunek", GatunekBson },
    { "czas", CzasTrwania },
    { "aktorzy", new BsonArray(Aktorzy) },
    { "ocena", Ocena },
    { "opis", Opis },
    { "data_dodania", new BsonDateTime(DateTime.UtcNow) }
};


    private static List<string> ToList(BsonValue? v)
    {
        if (v == null || v.IsBsonNull) return new();
        if (v.IsBsonArray) return v.AsBsonArray.Select(x => x.ToString()!).ToList();
        return new() { v.ToString()! };
    }
    public static Film FromBson(BsonDocument d) => new()
    {
        Id = d["_id"].AsObjectId,
        Tytul = d.GetValue("tytul", "").ToString()!,
        Rezyserzy = ToList(d.GetValue("rezyser", BsonNull.Value)),
        Gatunki = ToList(d.GetValue("gatunek", BsonNull.Value)),
        CzasTrwania = d.GetValue("czas", 0).ToInt32(),
        Aktorzy = ToList(d.GetValue("aktorzy", BsonNull.Value)),
        Ocena = d.GetValue("ocena", 0).ToDouble(),
        Opis = d.GetValue("opis", "").ToString()!
    };
}

public class Klient
{
    public ObjectId Id { get; set; }
    public string Imie { get; set; } = "";
    public string Nazwisko { get; set; } = "";
    public string Ulica { get; set; } = "";
    public string Miasto { get; set; } = "";
    public string Telefon { get; set; } = "";
    public DateTime DataRejestracji { get; set; }

    public string PelneImie => $"{Imie} {Nazwisko}";


    public static Klient FromBson(BsonDocument d)
    {
        var adres = d.GetValue("adres", new BsonDocument()).AsBsonDocument;
        return new Klient
        {
            Id = d["_id"].AsObjectId,
            Imie = d.GetValue("imie", "").ToString()!,
            Nazwisko = d.GetValue("nazwisko", "").ToString()!,
            Ulica = adres.GetValue("ulica", "").ToString()!,
            Miasto = adres.GetValue("miasto", "").ToString()!,
            Telefon = d.GetValue("telefon", "").ToString()!,
            DataRejestracji = d.Contains("data_rejestracji")
                ? d["data_rejestracji"].ToUniversalTime()
                : DateTime.UtcNow
        };
    }

    public BsonDocument ToBson() => new()
    {
        { "imie", Imie },
        { "nazwisko", Nazwisko },
        { "adres", new BsonDocument { { "ulica", Ulica }, { "miasto", Miasto } } },
        { "telefon", Telefon },
        { "data_rejestracji", new BsonDateTime(DataRejestracji) }
    };
}


public class Wypozyczenie
{
    public ObjectId Id { get; set; }
    public ObjectId IdKlienta { get; set; }
    public ObjectId IdFilmu { get; set; }
    public DateTime DataWypozyczenia { get; set; }
    public DateTime DataPlanowanegoZwrotu { get; set; }
    public DateTime? DataZwrotu { get; set; }

    public bool Aktywne => DataZwrotu == null;

    public static Wypozyczenie FromBson(BsonDocument d) => new()
    {
        Id = d["_id"].AsObjectId,
        IdKlienta = d["klient_id"].AsObjectId,
        IdFilmu = d["film_id"].AsObjectId,
        DataWypozyczenia = d["data_wypozyczenia"].ToUniversalTime(),
        DataPlanowanegoZwrotu = d["planowany_zwrot"].ToUniversalTime(),
        DataZwrotu = d.GetValue("faktyczny_zwrot", BsonNull.Value).IsBsonNull
        ? null
        : d["faktyczny_zwrot"].ToUniversalTime()
    };
}