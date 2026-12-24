# Am Code arbeiten

Stand: 2026-12-24. Alle Befehle vom Repo-Root aus.

## Einmal einrichten

1. **.NET 10.** Das Projekt läuft mit .NET 10, auch wenn ein neueres SDK installiert ist. Mit dem SDK 11 baut es, aber Starten und
   Testen brauchen zusätzlich die Laufzeit von .NET 10:
   ```bash
   sudo pacman -S aspnet-runtime-10.0     # Arch, CachyOS
   dotnet --list-runtimes                 # muss Microsoft.AspNetCore.App 10.0.x zeigen
   ```
2. **Werkzeug für Migrationen:** `dotnet tool restore` holt `dotnet-ef` in der passenden Version.
3. **Podman für die Tests erreichbar machen:** `systemctl --user enable --now podman.socket`
4. **In Rider `SmartHomeAutomation.slnx` öffnen**, nicht den Ordner.

## Ohne Container starten, zum Debuggen

Nur die Datenbank kommt aus dem Container. Api und Web startet man in Rider oder in zwei Terminals:

```bash
podman compose up -d postgres
dotnet run --project src/SmartHomeAutomation.Api --launch-profile http    # http://localhost:5055/scalar
dotnet run --project src/SmartHomeAutomation.Web                          # http://localhost:5252
```

| | Container | Rider / `dotnet run` |
|---|---|---|
| Oberfläche | 8081 | 5252 |
| API und Scalar | 8080 | 5055 |
| Datenbank | 5432 | dieselbe |

Beide benutzen **dieselbe Datenbank**, also auch dieselben Daten. Mit Simulator: [`simulated-kitchen.md`](simulated-kitchen.md),
"Ohne Container".

API ausprobieren: **Scalar** im Browser, oder `src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.http` in Rider (oben die Adresse anpassen).

## Bauen und testen

```bash
dotnet build
dotnet test
dotnet test tests/SmartHomeAutomation.Kitchen.Tests                    # nur ein Projekt
dotnet test --filter "FullyQualifiedName~ReceiptParserTests"           # nur eine Klasse
```

Warnungen brechen den Build ab (`TreatWarningsAsErrors`). So sammelt sich nichts an.

| Testprojekt | Prüft | Braucht Podman |
|---|---|---|
| `Inventory.Tests`, `Kitchen.Tests` | Regeln und Berechnungen, ohne Datenbank | nein |
| `Simulator.Tests` | Verhalten der virtuellen Geräte | nein |
| `Localization.Tests` | Ist jeder Text übersetzt? | nein |
| `Api.Tests` | Bilder und Bons lesen. Unter `Integration/` die ganze Api mit echtem Postgres | ja |

**Wohin mit einem neuen Test?** Lässt sich die Regel ohne Datenbank prüfen, dann ins Modul. Geht es um Speichern, HTTP oder beide
Module zusammen, dann nach `Api.Tests/Integration`. `StockAndJobTests` ist dort eine gute Vorlage.

## Datenbank ändern

Entity und Configuration anpassen, dann für das betroffene Modul (hier Kitchen, für Inventory beide Namen ersetzen):

```bash
dotnet ef migrations add <Name> \
  --project src/SmartHomeAutomation.Kitchen \
  --startup-project src/SmartHomeAutomation.Api \
  --context KitchenDbContext \
  --output-dir Data/Migrations
```

1. **Die erzeugte Datei lesen.** Steht dort `DropColumn` oder `DropTable`, gehen Daten verloren.
2. Api starten. Sie wendet offene Migrationen selbst an.
3. Doch falsch und noch nicht angewendet: derselbe Befehl mit `migrations remove` statt `migrations add <Name>`, ohne `--output-dir`.

Eine Migration, die schon irgendwo gelaufen ist, nicht mehr ändern, sondern eine neue anlegen.

In die Datenbank schauen. Die Anführungszeichen sind nötig, weil Postgres sonst alles klein schreibt:

```bash
podman compose exec postgres psql -U postgres -d smarthome -c 'SELECT "Name" FROM inventory."Products"'
```

## Neuer Text in der Oberfläche

In `T("…")` setzen und in `en.json` übersetzen. Vergisst man das, schlägt `TranslationTests` fehl und nennt die Stelle.
Mehr dazu: [`languages.md`](languages.md).

## Häufige Fehler

| Meldung | Ursache | Lösung |
|---|---|---|
| `You must install or update .NET to run this application` | Laufzeit für .NET 10 fehlt | siehe "Einmal einrichten", Punkt 1 |
| `Connection refused`, Port 5432 | Postgres läuft nicht | `podman compose up -d postgres` |
| Tests: `Docker is either not running or misconfigured` | Podman-Socket ist aus | `systemctl --user enable --now podman.socket` |
| Oberfläche auf 5252 erreicht die API nicht | Api läuft nicht auf 5055 | Startprofil `http` wählen |
| `address already in use` | Container und Rider wollen denselben Port, oder die Api läuft noch | alten Prozess beenden |
| `More than one DbContext was found` | `--context` fehlt | `KitchenDbContext` oder `InventoryDbContext` angeben |
| Änderung ist im Container nicht zu sehen | altes Image | `podman compose up -d --build` |
| Beim Start: `Auth:ApiKey ist gesetzt, aber Auth:Password fehlt` | nur der Schlüssel ist eingetragen | beide setzen oder keinen |
