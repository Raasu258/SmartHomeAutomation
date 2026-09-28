# TODO — offene Punkte

Stand: 2026-09-29. Reihenfolge = Vorschlag, in dem es abgearbeitet wird.
Legende: 🔴 blockiert Nutzung · 🟡 wichtig · ⚪ später

---

## 1. 🔴 Web-App im Browser verifizieren

**Status:** Container laufen, nginx liefert `index.html`, `_framework/*.js` (`application/javascript`),
`*.wasm` (`application/wasm`), CSS und `/api/*`-Proxy mit 200. Ob Blazor wirklich startet, ist
**nicht** geprüft (Headless-Screenshot kam zu früh und zeigt nur „Lädt…“, Playwright-Installation abgebrochen).

**Vorgehen:**
- `http://localhost:8081` im Browser öffnen, F12 → Console/Network auf Fehler prüfen.
- Typische Ursachen, falls es hängt: fehlende Fingerprint-Datei, falscher MIME-Typ,
  Service-Worker cached alte Version (DevTools → Application → Unregister).
- Danach die Seiten durchklicken: Start, Produkte (anlegen/bearbeiten/archivieren), Rezept anlegen, Job anlegen.

## 2. 🔴 `RecipesPage.razor` (`/recipes`)

**Status:** fehlt. Nav-Link „Rezepte“ und Zurück-Link der Rezeptdetailseite landen auf 404.

**Vorgehen:** `src/SmartHomeAutomation.UI/Pages/RecipesPage.razor`, aufgebaut wie `JobsPage.razor`:
- `@page "/recipes"`, `@inject RecipesApi`, `PageHeader` mit „Neu“-Button → `recipes/new`.
- `RecipesApi.GetAllAsync()` → `MudList<RecipeSummaryDto>`, Eintrag verlinkt auf `recipes/{id}`,
  Sekundärtext: Portionen · Kochzeit (`ToLabel()`), dazu `DietChips`.
- Suchfeld (clientseitiger Filter auf Name), `LoadError` mit Retry.
- Offen: selbst schreiben (gute Übung, ~60 Zeilen) oder von Claude anlegen lassen.

## 3. 🟡 Android-App (`src/SmartHomeAutomation.Mobile`)

**Ziel:** MAUI Blazor Hybrid, nur Android, nutzt dieselbe UI-RCL wie die Web-App.

**Vorgehen:**
- Projekt aus dem `maui-blazor`-Template erzeugen, nur `Platforms/Android` behalten.
- csproj: `<TargetFramework>net10.0-android</TargetFramework>` (Singular, überschreibt
  `Directory.Build.props`), `UseMaui`, `SingleProject`, `ApplicationId de.smarthome.app`,
  Pakete `Microsoft.Maui.Controls`, `Microsoft.AspNetCore.Components.WebView.Maui`,
  `Microsoft.Extensions.Logging.Debug` (Versionen stehen schon in `Directory.Packages.props`).
- `MainPage.xaml`: `BlazorWebView` mit RootComponent `Routes` aus `SmartHomeAutomation.UI`.
- `wwwroot/index.html`: MudBlazor-CSS/JS, `_content/SmartHomeAutomation.UI/smarthome.css`, `blazor.webview.js`.
- `MauiServerSettings : IServerSettings` → Adresse in `Preferences` gespeichert, `IsEditable = true`,
  Default `http://10.0.2.2:8080` (Emulator → Host). In `MauiProgram`: `AddSmartHomeUi(new MauiServerSettings())`.
- `AndroidManifest.xml`: `android:usesCleartextTraffic="true"` (lokal nur HTTP) + INTERNET-Permission.
- Build: `dotnet build -f net10.0-android -p:AndroidSdkDirectory=$HOME/Android/Sdk -p:JavaSdkDirectory=/usr/lib/jvm/java-21-openjdk`,
  Test im Emulator `Pixel_10_Pro_XL`.
- Echtes Handy im WLAN: in der App die PC-IP eintragen, `firewall-cmd --add-port=8080/tcp` freigeben.
- **Nicht** in Docker-Builds aufnehmen.

## 4. 🟡 Solution-Build absichern

**Problem:** Mit dem Mobile-Projekt in der `.slnx` scheitert `dotnet build` auf Maschinen ohne
`maui-android`-Workload (z. B. CI, andere Rechner).

**Vorgehen:** Prüfen, ob `dotnet build SmartHomeAutomation.slnx` durchläuft. Falls nicht:
Mobile in einen eigenen Solution-Ordner packen und in CI gezielt die Backend-/Web-Projekte bauen,
oder eine zweite `SmartHomeAutomation.Backend.slnf` (Solution-Filter) anlegen.
Dockerfiles kopieren nur benötigte csproj → nicht betroffen.

## 5. 🟡 `CLAUDE.md` an die Arbeitsweise anpassen

**Problem:** Dort steht „I write the code myself“, tatsächlich schreibt Claude seit 2026-09-29 den Code
und du steuerst Design/Entscheidungen.

**Vorgehen:** Abschnitt umformulieren, z. B.: „Claude implementiert end-to-end; ich entscheide Design.
Vor größeren Änderungen kurz den Plan nennen. Ausgewählte Stücke schreibe ich selbst (markiert im TODO).“

## 6. 🟡 Tests

**Status:** `tests/*` enthalten nur `UnitTest1.cs`.

**Vorgehen:**
- **Unit-Tests Domain** (xUnit): `Job.ReplaceItems` (Merge/Summieren/Entfernen), Rezept-Validierung
  (zu viel verplante Zutatenmenge), `Product` Archivieren/Wiederherstellen.
- **Integrationstests API** mit `WebApplicationFactory<Program>` + Testcontainers-Postgres:
  die curl-Szenarien von vorher als Tests (Duplikat → 409, Nicht-Lebensmittel → 400,
  Rezept löschen mit Job → 409, 404-Fälle, kaputtes JSON → 400).
- Gut geeignet zum Selbstschreiben.

## 7. ⚪ Eigene `ConflictException` statt `InvalidOperationException`

**Problem:** `DomainExceptionHandler` mappt jede `InvalidOperationException` auf 409 — auch echte
Programmierfehler aus dem Framework (z. B. EF „sequence contains no elements“) würden als 409 statt 500 enden.

**Vorgehen:** `ConflictException` (und evtl. `ValidationException` statt `ArgumentException`) in einem
kleinen gemeinsamen Ort definieren, in Services werfen, Handler-Switch darauf umstellen.

## 8. ⚪ `WarningsAsErrors` in `Directory.Build.props`

**Problem:** `<WarningsAsErrors>true</WarningsAsErrors>` ist wirkungslos — die Property erwartet eine
Liste von Warnungs-IDs. Gemeint ist `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.

**Vorgehen:** Umstellen, bauen, entstehende Warnungen (v. a. Nullable) beheben. Evtl. zunächst nur
`<WarningsAsErrors>nullable</WarningsAsErrors>`, falls es zu viele sind.

## 9. ⚪ Fachliche Features aus der Roadmap

- **`JobStatus`** (Pending → Running → Done/Cancelled): Enum + Übergänge per Switch-Expression in `Job`,
  Endpunkte `POST /api/kitchen/jobs/{id}/start|complete|cancel`, Anzeige/Buttons in `JobDetailPage`.
- **`StockEntry` / Lagerorte** (Phase 4): Bestand pro Produkt mit Menge, Einheit, Kaufdatum, MHD;
  eigene Seite „Vorrat“ in der UI.
- **Verfügbarkeit** (Phase 5): `GET /api/kitchen/recipes/{id}/availability` — Kitchen fragt über
  `IProductCatalog`/Stock-Service den Bestand ab und liefert fehlende Zutaten. Anzeige auf der Rezeptdetailseite.

## 10. ⚪ Später / Hosting

- PWA-Installation braucht **HTTPS** (außer `localhost`) → Reverse-Proxy mit Zertifikat (Caddy/Traefik) beim Hosting.
- Eventuell einheitlicher Response-Wrapper für API-Antworten (bewusst noch offen, ProblemDetails reicht aktuell).
- Nichts ist committed — nach Punkt 1–2 sinnvoller Zeitpunkt für einen Commit.
