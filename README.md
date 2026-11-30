# Wypożyczalnia filmów – CRUD w chmurze (Azure + MongoDB Atlas + CI/CD)

Aplikacja ASP.NET Core 8 (Minimal API + interfejs w `wwwroot/index.html`) z bazą MongoDB Atlas, wdrażana na Azure App Service przez GitHub Actions.
Logika z wersji konsolowej bez zmian: limit 3 wypożyczeń, 2 dni wypożyczenia, blokada usuwania wypożyczonych filmów / klientów z aktywnymi wypożyczeniami.

## Endpointy
| Zasób | Metody |
|---|---|
| `/api/filmy`, `/api/filmy/{id}` | GET, POST, PUT, DELETE |
| `/api/klienci`, `/api/klienci/{id}` | GET, POST, PUT, DELETE |
| `/api/wypozyczenia` | GET, POST |
| `/api/wypozyczenia/{id}/zwrot` | POST |
| `/health` | GET |

## Zmienne środowiskowe
- `MONGODB_URI` – connection string z Atlas (`mongodb+srv://...`)
- `ADMIN_API_KEY` – opcjonalnie; wtedy API wymaga nagłówka `X-Api-Key` (klucz wpisujesz w polu w UI)

## Uruchomienie lokalne
```
export MONGODB_URI="mongodb://localhost:27017"
dotnet run
```
(lub Docker: `docker build -t wypozyczalnia . && docker run -p 8080:8080 -e MONGODB_URI=... wypozyczalnia`)

## Wdrożenie: Azure + Atlas

### 1. MongoDB Atlas
1. Utwórz darmowy klaster M0 i użytkownika bazy.
2. Network Access → dodaj `0.0.0.0/0` (prosta opcja do projektu; produkcyjnie ogranicz do wychodzących IP App Service).
3. Connect → Drivers → skopiuj connection string, podstaw hasło. Baza w kodzie nazywa się `Projekt`.

### 2. Azure App Service (Azure Portal lub CLI)
```
az group create -n rg-wypozyczalnia -l polandcentral
az appservice plan create -g rg-wypozyczalnia -n plan-wypozyczalnia --is-linux --sku F1
az webapp create -g rg-wypozyczalnia -p plan-wypozyczalnia -n <UNIKALNA-NAZWA> --runtime "DOTNETCORE:8.0"
az webapp config appsettings set -g rg-wypozyczalnia -n <UNIKALNA-NAZWA> --settings MONGODB_URI="<connection string>" ADMIN_API_KEY="<klucz>"
az webapp config set -g rg-wypozyczalnia -n <UNIKALNA-NAZWA> --generic-configurations '{"healthCheckPath": "/health"}'
```
(Jeśli region `polandcentral` jest niedostępny dla Twojej subskrypcji, użyj np. `westeurope`.)

### 3. GitHub Actions (CI/CD)
1. Azure Portal → Twoja aplikacja → **Download publish profile** (albo `az webapp deployment list-publishing-profiles ... --xml`).
2. GitHub → Settings → Secrets and variables → Actions → nowy sekret `AZURE_WEBAPP_PUBLISH_PROFILE` z całą zawartością pliku.
3. W `.github/workflows/ci-cd.yml` ustaw `AZURE_WEBAPP_NAME` na nazwę aplikacji.
4. `git push` na `main` → **build → publish → deploy → test /health**. Pull requesty tylko budują.

Aplikacja będzie pod `https://<UNIKALNA-NAZWA>.azurewebsites.net`.

> Login `admin/admin123` z wersji konsolowej zastępuje opcjonalny `ADMIN_API_KEY`.
