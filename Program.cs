using MongoDB.Bson;
using Wypozyczalnia;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(_ => new Baza());

var app = builder.Build();

// Opcjonalne zabezpieczenie zapisu/odczytu API kluczem (zmienna środowiskowa ADMIN_API_KEY).
var apiKey = Environment.GetEnvironmentVariable("ADMIN_API_KEY");

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", (Baza b) =>
{
    try { b.PobierzFilmy(); return Results.Ok(new { status = "ok" }); }
    catch (Exception ex) { return Results.Json(new { status = "db_error", ex.Message }, statusCode: 503); }
});

var api = app.MapGroup("/api");
api.AddEndpointFilter(async (ctx, next) =>
{
    if (!string.IsNullOrEmpty(apiKey) &&
        ctx.HttpContext.Request.Headers["X-Api-Key"].ToString() != apiKey)
        return Results.Unauthorized();
    return await next(ctx);
});

static bool Id(string? s, out ObjectId id) => ObjectId.TryParse(s, out id);

// ---------- FILMY ----------
api.MapGet("/filmy", (Baza b) =>
{
    var zajete = b.WypozyczoneFilmy();
    return b.PobierzFilmy().Select(f => FilmDto.Z(f, !zajete.Contains(f.Id)));
});

api.MapGet("/filmy/{id}", (string id, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    var f = b.PobierzFilmy().FirstOrDefault(x => x.Id == oid);
    return f is null ? Results.NotFound() : Results.Ok(FilmDto.Z(f, !b.WypozyczoneFilmy().Contains(oid)));
});

api.MapPost("/filmy", (FilmDto d, Baza b) =>
{
    var blad = d.Waliduj();
    if (blad != null) return Results.BadRequest(blad);
    var f = d.NaFilm();
    b.DodajFilm(f);
    return Results.Created($"/api/filmy", new { message = "Dodano film." });
});

api.MapPut("/filmy/{id}", (string id, FilmDto d, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    var blad = d.Waliduj();
    if (blad != null) return Results.BadRequest(blad);
    var f = d.NaFilm();
    f.Id = oid;
    return b.AktualizujFilm(f) ? Results.NoContent() : Results.NotFound();
});

api.MapDelete("/filmy/{id}", (string id, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    if (b.WypozyczoneFilmy().Contains(oid)) return Results.Conflict("Film jest aktualnie wypożyczony.");
    return b.UsunFilm(oid) ? Results.NoContent() : Results.NotFound();
});

// ---------- KLIENCI ----------
api.MapGet("/klienci", (Baza b) => b.PobierzKlientow().Select(KlientDto.Z));

api.MapGet("/klienci/{id}", (string id, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    var k = b.PobierzKlientow().FirstOrDefault(x => x.Id == oid);
    return k is null ? Results.NotFound() : Results.Ok(KlientDto.Z(k));
});

api.MapPost("/klienci", (KlientDto d, Baza b) =>
{
    var blad = d.Waliduj();
    if (blad != null) return Results.BadRequest(blad);
    var k = d.NaKlienta();
    b.DodajKlienta(k);
    return Results.Created("/api/klienci", new { message = "Dodano klienta." });
});

api.MapPut("/klienci/{id}", (string id, KlientDto d, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    var blad = d.Waliduj();
    if (blad != null) return Results.BadRequest(blad);
    var k = d.NaKlienta();
    k.Id = oid;
    return b.AktualizujKlienta(k) ? Results.NoContent() : Results.NotFound();
});

api.MapDelete("/klienci/{id}", (string id, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    var aktywne = b.LiczbaAktywnychWypozyczen(oid);
    if (aktywne > 0) return Results.Conflict($"Klient ma {aktywne} niezwrócone filmy.");
    return b.UsunKlienta(oid) ? Results.NoContent() : Results.NotFound();
});

// ---------- WYPOŻYCZENIA ----------
api.MapGet("/wypozyczenia", (Baza b) =>
{
    var klienci = b.PobierzKlientow().ToDictionary(k => k.Id);
    var filmy = b.PobierzFilmy().ToDictionary(f => f.Id);
    return b.PobierzWypozyczenia()
        .OrderByDescending(w => w.DataWypozyczenia)
        .Select(w => new WypozyczenieDto(
            w.Id.ToString(),
            w.IdKlienta.ToString(), klienci.GetValueOrDefault(w.IdKlienta)?.PelneImie ?? "(nieznany)",
            w.IdFilmu.ToString(), filmy.GetValueOrDefault(w.IdFilmu)?.Tytul ?? "(nieznany)",
            w.DataWypozyczenia, w.DataPlanowanegoZwrotu, w.DataZwrotu));
});

api.MapPost("/wypozyczenia", (WypozyczenieRequest r, Baza b) =>
{
    if (!Id(r.FilmId, out var fid) || !Id(r.KlientId, out var kid))
        return Results.BadRequest("Nieprawidłowe id filmu lub klienta.");
    var film = b.PobierzFilmy().FirstOrDefault(f => f.Id == fid);
    var klient = b.PobierzKlientow().FirstOrDefault(k => k.Id == kid);
    if (film is null || klient is null) return Results.NotFound("Nie znaleziono filmu lub klienta.");

    var blad = b.Wypozycz(film, klient, out var w);
    return blad != null
        ? Results.Conflict(blad)
        : Results.Ok(new { message = "Wypożyczono.", planowanyZwrot = w!.DataPlanowanegoZwrotu });
});

api.MapPost("/wypozyczenia/{id}/zwrot", (string id, Baza b) =>
{
    if (!Id(id, out var oid)) return Results.BadRequest("Nieprawidłowe id.");
    return b.Zwroc(oid) ? Results.NoContent() : Results.NotFound("Brak aktywnego wypożyczenia o tym id.");
});

app.Run();

// ---------- DTO ----------
record FilmDto(string? Id, string Tytul, List<string> Rezyserzy, List<string> Gatunki,
               int CzasTrwania, List<string> Aktorzy, double Ocena, string Opis, bool? Dostepny)
{
    public static FilmDto Z(Film f, bool dostepny) => new(f.Id.ToString(), f.Tytul, f.Rezyserzy, f.Gatunki,
        f.CzasTrwania, f.Aktorzy, f.Ocena, f.Opis, dostepny);

    public string? Waliduj()
    {
        if (string.IsNullOrWhiteSpace(Tytul)) return "Tytuł jest wymagany.";
        if (Rezyserzy is null || Rezyserzy.Count == 0) return "Podaj co najmniej jednego reżysera.";
        if (Gatunki is null || Gatunki.Count == 0) return "Podaj co najmniej jeden gatunek.";
        if (CzasTrwania <= 0) return "Czas trwania musi być dodatni.";
        if (Ocena < 0 || Ocena > 10) return "Ocena musi być w zakresie 0-10.";
        return null;
    }

    public Film NaFilm() => new()
    {
        Tytul = Tytul.Trim(),
        Rezyserzy = Rezyserzy,
        Gatunki = Gatunki,
        CzasTrwania = CzasTrwania,
        Aktorzy = Aktorzy ?? new(),
        Ocena = Ocena,
        Opis = Opis ?? ""
    };
}

record KlientDto(string? Id, string Imie, string Nazwisko, string Ulica, string Miasto, string Telefon)
{
    public static KlientDto Z(Klient k) => new(k.Id.ToString(), k.Imie, k.Nazwisko, k.Ulica, k.Miasto, k.Telefon);

    public string? Waliduj() =>
        string.IsNullOrWhiteSpace(Imie) || string.IsNullOrWhiteSpace(Nazwisko) ||
        string.IsNullOrWhiteSpace(Ulica) || string.IsNullOrWhiteSpace(Miasto) ||
        string.IsNullOrWhiteSpace(Telefon)
            ? "Wszystkie pola klienta są wymagane."
            : null;

    public Klient NaKlienta() => new()
    {
        Imie = Imie.Trim(), Nazwisko = Nazwisko.Trim(), Ulica = Ulica.Trim(),
        Miasto = Miasto.Trim(), Telefon = Telefon.Trim()
    };
}

record WypozyczenieRequest(string FilmId, string KlientId);

record WypozyczenieDto(string Id, string KlientId, string Klient, string FilmId, string Film,
                       DateTime DataWypozyczenia, DateTime PlanowanyZwrot, DateTime? FaktycznyZwrot);
