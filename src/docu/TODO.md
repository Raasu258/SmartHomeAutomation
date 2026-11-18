---

## Übernommen aus der alten src/ToDo.md

- Search with Keyboard Input to get the correct item in a bigger list ([Program.cs](../SmartHomeAutomation.Web/Program.cs))

---

# TODO — offene Punkte

Stand: 2026-09-29 (abends, Windows 11 + Docker Desktop). Reihenfolge = Vorschlag.
Legende: 🔴 blockiert Nutzung · 🟡 wichtig · ⚪ später · ✍️ selbst schreiben (Claude gibt nur Hinweise)

---

## Erledigt (2026-09-29)

- ✅ `RecipesPage.razor` (`/recipes`): Liste mit Suche, Portionen · Kochzeit, „Neu“-Button.
  `RecipeSummaryDto` hat dafür `Servings` bekommen. Diät-/Allergen-Chips bewusst **nicht** in der Liste
  (bräuchte pro Rezept alle Zutaten + Katalogabfrage → erst, wenn es gebraucht wird).
- ✅ `ConflictException` in neuem Projekt `SmartHomeAutomation.SharedKernel`. `DomainExceptionHandler` mappt nur noch
  diese auf 409; `InvalidOperationException` wird jetzt ein 500 (z. B. `JobService` „gespeichert, aber nicht gefunden“).
- ✅ `TreatWarningsAsErrors` statt wirkungslosem `WarningsAsErrors=true`. Build war danach sofort sauber.

## 1. 🔴 Web-App im Browser verifizieren

- `docker compose up -d --build` (neu bauen, der Code hat sich geändert!), dann `http://localhost:8081`.
- F12 → Console/Network auf Fehler prüfen. Hängt es bei „Lädt…“: fehlende Fingerprint-Datei, falscher MIME-Typ,
  oder der Service Worker cached eine alte Version (DevTools → Application → Service Workers → Unregister).
- Durchklicken: Start, Produkte (anlegen/bearbeiten/archivieren), Rezepte-Liste + Suche, Rezept anlegen,
  Job anlegen, Rezept löschen, das noch in einem Job steckt → Snackbar mit 409-Meldung.
- API allein: `http://localhost:8080/scalar`.

## 2. 🟡 `CLAUDE.md` an die Arbeitsweise anpassen — **du selbst**

Claude darf seine eigenen Regeln nicht erweitern (wurde vom Permission-System zu Recht blockiert).
Vorschlag zum Übernehmen:

> This is a learning project. Claude implements end-to-end; I decide design and direction.
> - Before larger changes, briefly state the plan.
> - Pieces marked ✍️ in `docu/TODO.md` I write myself: only hints (concept → API name → signature).
> - When I share an error, explain the cause first. Reviewing my code is welcome.

## 3. 🟡 ✍️ Tests

**Status:** `tests/*` enthalten nur `UnitTest1.cs`. `InternalsVisibleTo` ist in beiden Modulen schon gesetzt.

- **Unit-Tests Domain** (xUnit, ohne DB): `Job.ReplaceItems` (Duplikate summieren, Entfernen, Servings ändern),
  `Recipe.AddStep` mit zu viel verplanter Zutatenmenge → `ArgumentException`, `Recipe.RemoveIngredient`
  entfernt die Zutat auch aus den Schritten, `Product.Rename` mit Leerzeichen/zu lang, `Job.Reschedule` mit Nicht-UTC.
- **Integrationstests API**: `WebApplicationFactory<Program>` (Paket `Microsoft.AspNetCore.Mvc.Testing`) +
  `Testcontainers.PostgreSql`. Szenarien: Duplikat → 409, Nicht-Lebensmittel als Zutat → 400,
  Rezept mit Job löschen → 409, unbekannte Id → 404, kaputtes JSON → 400.
  Stolperstein: `Program` ist top-level → in `Program.cs` `public partial class Program;` ergänzen.
- Paketversionen in `Directory.Packages.props` eintragen (Central Package Management).

## 4. 🟡 Android-App (`src/SmartHomeAutomation.Mobile`)

**Voraussetzung auf diesem Rechner (fehlt noch):** `dotnet workload install maui-android` (Admin-Terminal),
danach Android SDK + JDK: am einfachsten Android Studio installieren, oder
`dotnet build -t:InstallAndroidDependencies -f net10.0-android "-p:AndroidSdkDirectory=C:\Android\sdk" "-p:AcceptAndroidSDKLicenses=True"`.

- Projekt aus dem `maui-blazor`-Template, nur `Platforms/Android` behalten.
- csproj: `<TargetFramework>net10.0-android</TargetFramework>` (überschreibt `Directory.Build.props`), `UseMaui`,
  `SingleProject`, `ApplicationId de.smarthome.app`; Pakete `Microsoft.Maui.Controls`,
  `Microsoft.AspNetCore.Components.WebView.Maui`, `Microsoft.Extensions.Logging.Debug` (Versionen schon zentral).
- `MainPage.xaml`: `BlazorWebView`, RootComponent `Routes` aus `SmartHomeAutomation.UI`.
- `wwwroot/index.html`: MudBlazor-CSS/JS, `_content/SmartHomeAutomation.UI/smarthome.css`, `_framework/blazor.webview.js`.
- `MauiServerSettings : IServerSettings` → Adresse in `Preferences`, `IsEditable = true`,
  Default `http://10.0.2.2:8080` (Emulator → Host). `MauiProgram`: `AddSmartHomeUi(new MauiServerSettings())`.
- `AndroidManifest.xml`: `android:usesCleartextTraffic="true"` + INTERNET-Permission.
- Echtes Handy im WLAN: PC-IP in der App eintragen, Windows-Firewall öffnen (Admin-PowerShell):
  `New-NetFirewallRule -DisplayName "SmartHome API" -Direction Inbound -Protocol TCP -LocalPort 8080 -Action Allow`.
- **Nicht** in Docker-Builds aufnehmen.

## 5. 🟡 Solution-Build absichern (erst relevant mit Punkt 4)

Mit dem Mobile-Projekt in der `.slnx` scheitert `dotnet build` ohne `maui-android`-Workload.
Lösung: `SmartHomeAutomation.Backend.slnf` (Solution-Filter ohne Mobile) für CI/andere Rechner.
Dockerfiles kopieren nur benötigte csproj → nicht betroffen.

## 6. ⚪ ✍️ Fachliche Features aus der Roadmap

- **`JobStatus`** (Pending → Running → Done/Cancelled): Enum + Übergänge per Switch-Expression in `Job`,
  ungültiger Übergang → `ConflictException`. Migration `AddJobStatus`, Endpunkte
  `POST /api/kitchen/jobs/{id}/start|complete|cancel`, Buttons in `JobDetailPage`. Guter erster Durchstich durch alle Schichten.
- **Vorrat: Lagerorte, `StockEntry`, Verbrauchen, `ProductBarcode`, Standardkatalog** →
  Plan und Aufteilung in [`plan/inventory_stock_guide.md`](plan/inventory_stock_guide.md).
- **Verfügbarkeit** (Phase 5): `GET /api/kitchen/recipes/{id}/availability`, Anzeige auf der Rezeptdetailseite.

## 7. ⚪ Aufräumen / Später

- `Kitchen/Application/Helper/ResponseWrapper.cs` ist `public` und ungenutzt → löschen oder bewusst einführen
  (ProblemDetails reicht aktuell).
- `TargetFramework`/`Nullable`/`ImplicitUsings` stehen doppelt in den csproj und in `Directory.Build.props` → aus den csproj entfernen.
- PWA-Installation braucht **HTTPS** (außer `localhost`) → Reverse-Proxy mit Zertifikat (Caddy/Traefik) beim Hosting.
