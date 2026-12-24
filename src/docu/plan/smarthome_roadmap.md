# SmartHome — Lern-Roadmap v2

> **Stand 2026-12-24: Phase 0 bis 5 sind umgesetzt.** Das hier ist der Lernplan vom Anfang und bleibt zum Nachlesen, vor allem
> für Lernfragen, Spickzettel und Fehlertabelle. Der heutige Stand steht in [`architecture.md`](../architecture.md), die
> aktuellen Befehle in [`development.md`](../development.md). Unterschiede zum Plan:
>
> | Im Plan | Heute |
> |---|---|
> | `SmartHome.…` | `SmartHomeAutomation.…` |
> | DTOs im Modul | eigene Projekte `*.Contracts`, weil die Oberfläche sie auch braucht |
> | `Item` | `Product`, dazu `FoodProduct` und `ProductVariant` |
> | Lagerort mit übergeordnetem Ort (`ParentId`) | nur ein Name, Verschachtelung steht im Parkplatz des Stock-Guides |
> | `Job.AdvanceStep` | der `KitchenRunner` geht die Checkliste durch |
> | Ungültiger Statuswechsel wirft `InvalidOperationException` | `ConflictException`, damit 409 statt 500 ankommt |
> | nur Nullable-Warnungen sind Fehler | alle Warnungen sind Fehler |
> | `ICookingStepExecutor` für Geräte | `IStationGateway`, dahinter MQTT |

Ziel: C# (modernes Sprachniveau) und EF Core wirklich verstehen. Diese Roadmap liefert dir **Struktur, Befehle, API-Namen und Lernfragen** — den Code schreibst du selbst.

Alle Befehle werden **vom Repo-Root (`SmartHome/`) aus** ausgeführt. Kein `cd` quer durch Unterordner, keine `../../..`-Pfade.

---

## Zielstruktur

```
SmartHome/
├── SmartHome.slnx                ← Solution (neues .slnx-Format ab .NET 10)
├── Directory.Build.props         ← Compiler-Einstellungen für ALLE Projekte
├── Directory.Packages.props      ← ALLE NuGet-Versionen an einer Stelle
├── docker-compose.yml            ← Postgres für lokale Entwicklung
├── .config/dotnet-tools.json     ← dotnet-ef als lokales, versioniertes Tool
├── src/
│   ├── SmartHome.Api/            ← Composition Root, einzige ausführbare Anwendung
│   │   ├── Program.cs
│   │   └── Endpoints/
│   ├── SmartHome.Kitchen/        ← EIN Projekt pro Modul
│   │   ├── Domain/               ← Entities, Enums
│   │   ├── Data/                 ← DbContext, Configurations, Migrations
│   │   ├── Application/          ← Services, DTOs
│   │   └── KitchenModule.cs      ← AddKitchenModule(...)
│   └── SmartHome.Inventory/      ← gleicher Aufbau
└── tests/
    ├── SmartHome.Kitchen.Tests/
    └── SmartHome.Inventory.Tests/
```

## Die fünf Architektur-Regeln

1. **Ein Projekt pro Modul.** Domain/Data/Application sind Ordner, keine eigenen Projekte.
2. **Die Modulgrenze wird über Sichtbarkeit erzwungen.** Nur Service-Interfaces und DTOs sind `public`. Entities, `DbContext` und Service-Implementierungen sind `internal`. Der Compiler verhindert dann, dass ein Modul in die Interna eines anderen greift.
3. **Jedes Modul besitzt seine Daten.** Eigenes Postgres-Schema (`kitchen`, `inventory`), eigene Migrations-Historie, keine Foreign Keys über Modulgrenzen hinweg.
4. **Module kennen kein HTTP.** Endpunkte leben in `SmartHome.Api`, die Module bieten nur C#-Interfaces an.
5. **Jedes Modul registriert sich selbst** über eine Extension Method (`AddKitchenModule`). `Program.cs` bleibt kurz.

---

## Phase 0 — Setup

**Ziel:** Solution, Projekte, zentrale Einstellungen, Postgres, Git. Einmal sauber, dann nie wieder anfassen.

### 0.1 Solution und Projekte

```bash
mkdir SmartHome && cd SmartHome
git init
dotnet new gitignore
dotnet new sln -n SmartHome

dotnet new web      -n SmartHomeAutomation.Api             -o src/SmartHomeAutomation.Api
dotnet new classlib -n SmartHomeAutomation.Kitchen         -o src/SmartHomeAutomation.Kitchen
dotnet new classlib -n SmartHomeAutomation.Inventory       -o src/SmartHomeAutomation.Inventory
dotnet new xunit    -n SmartHomeAutomation.Kitchen.Tests   -o tests/SmartHomeAutomation.Kitchen.Tests
dotnet new xunit    -n SmartHomeAutomation.Inventory.Tests -o tests/SmartHomeAutomation.Inventory.Tests

rm src/SmartHome.Kitchen/Class1.cs src/SmartHome.Inventory/Class1.cs
```

`-o <pfad>` legt den Ordner an und erzeugt die `.csproj` direkt darin. Das verhindert die doppelte Verschachtelung aus dem ersten Versuch.

### 0.2 In die Solution aufnehmen und verdrahten

```bash
dotnet sln add \
  src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj \
  src/SmartHomeAutomation.Kitchen/SmartHomeAutomation.Kitchen.csproj \
  src/SmartHomeAutomation.Inventory/SmartHomeAutomation.Inventory.csproj \
  tests/SmartHomeAutomation.Kitchen.Tests/SmartHomeAutomation.Kitchen.Tests.csproj \
  tests/SmartHomeAutomation.Inventory.Tests/SmartHomeAutomation.Inventory.Tests.csproj

dotnet add src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj reference \
  src/SmartHomeAutomation.Kitchen/SmartHomeAutomation.Kitchen.csproj \
  src/SmartHomeAutomation.Inventory/SmartHomeAutomation.Inventory.csproj

dotnet add tests/SmartHomeAutomation.Kitchen.Tests/SmartHomeAutomation.Kitchen.Tests.csproj reference \
  src/SmartHomeAutomation.Kitchen/SmartHomeAutomation.Kitchen.csproj

dotnet add tests/SmartHomeAutomation.Inventory.Tests/SmartHomeAutomation.Inventory.Tests.csproj reference \
  src/SmartHomeAutomation.Inventory/SmartHomeAutomation.Inventory.csproj
```

Die Referenz Kitchen → Inventory kommt erst in Phase 5, bewusst.

### 0.3 Zentrale Einstellungen

```bash
dotnet new buildprops      # erzeugt Directory.Build.props
dotnet new packagesprops   # erzeugt Directory.Packages.props
```

In `Directory.Build.props` innerhalb von `<PropertyGroup>` ergänzen:

| Eigenschaft | Wert | Wirkung |
|---|---|---|
| `Nullable` | `enable` | Nullable Reference Types überall an |
| `ImplicitUsings` | `enable` | Standard-`using`s automatisch |
| `WarningsAsErrors` | `nullable` | Nur Nullable-Warnungen werden zu Fehlern. Zwingt dich, NRT wirklich zu lernen, ohne dass jede andere Warnung den Build blockiert |

`Directory.Packages.props` schaltet **Central Package Management** ein: Versionen stehen nur noch dort, in den `.csproj` steht nur `<PackageReference Include="..." />` ohne `Version`. Vorteil: Kitchen und Inventory können nie versehentlich verschiedene EF-Core-Versionen nutzen.

**Danach einmal `dotnet build`.** Kommt Fehler `NU1008`: Die xunit-Vorlage hat Versionen direkt in die Test-`.csproj` geschrieben. Für jedes Paket dort das `Version="..."` entfernen und stattdessen in `Directory.Packages.props` als `<PackageVersion Include="Paketname" Version="..." />` eintragen.

### 0.4 dotnet-ef als lokales Tool

```bash
dotnet new tool-manifest
dotnet tool install dotnet-ef
```

Lokal statt global: Die Version liegt im Repo (`.config/dotnet-tools.json`) und passt zur EF-Core-Version des Projekts. Nach einem frischen Clone reicht `dotnet tool restore`.

### 0.5 Postgres

`docker-compose.yml` im Repo-Root:

```yaml
services:
  postgres:
    image: postgres:17
    environment:
      POSTGRES_DB: smarthome
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: devpassword
    ports:
      - "5432:5432"
    volumes:
      - pgdata:/var/lib/postgresql/data
volumes:
  pgdata:
```

```bash
docker compose up -d
docker compose ps
```

### Checkpoint Phase 0

- [ ] `dotnet build` grün
- [ ] `docker compose ps` zeigt Postgres als `running`
- [ ] Rider: **`SmartHome.slnx` öffnen**, nicht den Ordner. Alle 5 Projekte sichtbar, Quick Documentation funktioniert
- [ ] Erster Commit

---

## Phase 1 — Kitchen-Domain und erste Unit-Tests

**Ziel:** Moderne C#-Syntax bewusst einsetzen. Noch keine Datenbank.

### Was du schreibst (in `src/SmartHome.Kitchen/Domain/`)

`Recipe`, `Ingredient`, `CookingStep`, `Job`, `JobStatus`. Alle `internal`.

Namespace-Konvention: `SmartHome.Kitchen.Domain` (file-scoped: `namespace SmartHome.Kitchen.Domain;`).

### Sprachfeatures, die du bewusst einsetzen sollst

| Feature | Wofür hier | Syntax |
|---|---|---|
| `required` | Pflichtfelder wie `Recipe.Name` | `public required string Name { get; set; }` |
| `init` | Werte, die nach dem Erzeugen nicht mehr ändern sollen (z.B. `Id`) | `public Guid Id { get; init; }` |
| Nullable Reference Types | Optionale Felder ehrlich markieren | `string?` vs. `string` |
| Expression-bodied members | Berechnete Werte | `public TimeSpan TotalDuration => ...;` |
| Switch-Expressions / Pattern Matching | Statusübergänge in `Job` | `Status switch { JobStatus.Pending => ..., _ => throw ... }` |
| `sealed` | Klassen, von denen niemand erben soll | `internal sealed class Job` |
| Collection Expressions | Listen initialisieren | `public List<Ingredient> Ingredients { get; set; } = [];` |

### Etwas Logik, damit es etwas zu testen gibt

`Job` bekommt kleine Zustandsübergänge, z.B. `Start()`, `AdvanceStep(int totalSteps)`, `Fail()`. Ungültige Übergänge (z.B. `Start()` auf einem fertigen Job) werfen `InvalidOperationException`. Das ist bewusst ein Stück Logik in der Entity: klein, fachlich, gut testbar.

`Recipe` bekommt eine berechnete Property, z.B. `TotalDuration` aus der Summe der `CookingStep.Duration`.

### Tests (in `tests/SmartHome.Kitchen.Tests/`)

Damit das Test-Projekt `internal`-Klassen sehen darf, in `SmartHome.Kitchen.csproj`:

```xml
<ItemGroup>
  <InternalsVisibleTo Include="SmartHome.Kitchen.Tests" />
</ItemGroup>
```

| xUnit | Bedeutung |
|---|---|
| `[Fact]` | Ein Test ohne Parameter |
| `[Theory]` + `[InlineData(...)]` | Ein Test, mehrfach mit verschiedenen Daten |
| `Assert.Equal(expected, actual)` | Gleichheit prüfen |
| `Assert.Throws<InvalidOperationException>(() => ...)` | Erwartete Exception prüfen |

```bash
dotnet test
```

### Lernfragen

- Warum sind die Entities `internal` und nicht `public`?
- Was ist der Unterschied zwischen `required` und einem Konstruktor-Parameter?
- Was passiert beim Vergleich zweier `record`-Instanzen vs. zweier `class`-Instanzen mit gleichen Werten?

### Checkpoint Phase 1

- [ ] `dotnet build` ohne Nullable-Fehler
- [ ] Mindestens 5 grüne Tests (gültige und ungültige Statusübergänge, `TotalDuration`)

---

## Phase 2 — Datenbank anbinden: DbContext, Modul-Registrierung, erste Migration

**Ziel:** EF Core von Grund auf verstehen. Die Api wird **jetzt** verdrahtet, damit `dotnet ef` gegen die echte Konfiguration läuft.

### 2.1 Pakete

```bash
dotnet add src/SmartHome.Kitchen/SmartHome.Kitchen.csproj package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add src/SmartHome.Api/SmartHome.Api.csproj package Microsoft.EntityFrameworkCore.Design
```

Wichtig: `Design` gehört in das **Startup-Projekt** (die Api), nicht ins Modul. Sonst verweigert `dotnet ef` den Dienst.

### 2.2 Was du schreibst

**`Data/KitchenDbContext.cs`** — `internal sealed class KitchenDbContext : DbContext`

| Baustein | API | Warum |
|---|---|---|
| Konstruktor | `KitchenDbContext(DbContextOptions<KitchenDbContext> options) : base(options)` | Die Verbindung wird von außen reingereicht |
| Tabellen | `DbSet<Recipe> Recipes => Set<Recipe>();` usw. | Eine Property pro Tabelle |
| Eigenes Schema | `modelBuilder.HasDefaultSchema("kitchen");` in `OnModelCreating` | Kitchen-Tabellen landen in `kitchen.*` |
| Configurations laden | `modelBuilder.ApplyConfigurationsFromAssembly(typeof(KitchenDbContext).Assembly);` | Findet alle `IEntityTypeConfiguration<T>` im Modul |

**Kein `OnConfiguring`.** Der Connection-String gehört nicht ins Modul. Die Api entscheidet, wohin verbunden wird.

**`Data/Configurations/*.cs`** — nach der Regel aus dem Chat: Beziehungen einmal, von der "One"-Seite aus (in `RecipeConfiguration`). Die anderen Configurations enthalten nur Feld-Regeln.

| Fluent API | SQL |
|---|---|
| `HasMany(...).WithOne(...).HasForeignKey(...)` | `FOREIGN KEY ... REFERENCES` |
| `.OnDelete(DeleteBehavior.Cascade)` / `.Restrict` | `ON DELETE CASCADE` / `RESTRICT` |
| `.IsRequired()` | `NOT NULL` |
| `.HasMaxLength(200)` | `VARCHAR(200)` |
| `.HasPrecision(10, 2)` | `NUMERIC(10,2)` |
| `.HasConversion<string>()` | Enum als lesbarer Text statt Zahl |
| `.HasIndex(...).IsUnique()` | `CREATE UNIQUE INDEX` |

**`KitchenModule.cs`** — `public static class KitchenModule`

Signatur:
```csharp
public static IServiceCollection AddKitchenModule(this IServiceCollection services, string connectionString)
```

| Was rein muss | API |
|---|---|
| DbContext registrieren | `services.AddDbContext<KitchenDbContext>(options => ...)` |
| Postgres + Connection-String | `options.UseNpgsql(connectionString, npgsql => ...)` |
| Eigene Migrations-Historie im eigenen Schema | `npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "kitchen")` |
| Rückgabe | `return services;` (damit Aufrufe verkettbar sind) |

Das Modul bekommt einen `string`, kein `IConfiguration`. So hängt das Modul nicht am Konfigurationssystem der Api.

### 2.3 Api verdrahten

`src/SmartHome.Api/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "SmartHome": "Host=localhost;Port=5432;Database=smarthome;Username=postgres;Password=devpassword"
  }
}
```

In `Program.cs`:

| Schritt | API |
|---|---|
| Connection-String lesen | `builder.Configuration.GetConnectionString("SmartHome")` |
| Fehlt er, sofort abbrechen | `?? throw new InvalidOperationException("...")` |
| Modul registrieren | `builder.Services.AddKitchenModule(connectionString);` |

### 2.4 Erste Migration

```bash
dotnet ef migrations add InitialCreate \
  --project src/SmartHome.Kitchen \
  --startup-project src/SmartHome.Api \
  --context KitchenDbContext \
  --output-dir Data/Migrations
```

**Bevor du irgendetwas anwendest:** Die erzeugte Datei in `src/SmartHome.Kitchen/Data/Migrations/` komplett lesen. Dann das SQL ansehen:

```bash
dotnet ef migrations script \
  --project src/SmartHome.Kitchen \
  --startup-project src/SmartHome.Api \
  --context KitchenDbContext
```

Erst dann anwenden:

```bash
dotnet ef database update \
  --project src/SmartHome.Kitchen \
  --startup-project src/SmartHome.Api \
  --context KitchenDbContext
```

Tabellen direkt in Postgres prüfen:

```bash
docker compose exec postgres psql -U postgres -d smarthome -c '\dt kitchen.*'
```

### Optional, weil du SQL magst

EF Core benennt Tabellen und Spalten standardmäßig wie die C#-Properties (`"Recipes"`, `"RecipeId"`). In Postgres musst du die dann im SQL in Anführungszeichen schreiben. Das Paket `EFCore.NamingConventions` mit `.UseSnakeCaseNamingConvention()` erzeugt stattdessen `recipes`, `recipe_id`. Reine Geschmacksfrage. Wenn, dann **vor** der ersten Migration entscheiden.

### Lernfragen

- Warum gibt es hier kein `OnConfiguring` mehr?
- Warum steht die FK-Property auf der "Many"-Seite?
- Was genau steht im `ModelSnapshot` und wofür braucht EF ihn bei der nächsten Migration?
- Welche `DeleteBehavior` hat EF für `Job → Recipe` gewählt, wenn du nichts konfigurierst? Willst du das so?
- Was macht `MigrationsHistoryTable`, und was würde ohne passieren, sobald Inventory eine eigene Migration bekommt?

### Checkpoint Phase 2

- [ ] Migration erzeugt, gelesen, angewendet
- [ ] `\dt kitchen.*` zeigt deine Tabellen und `__EFMigrationsHistory`
- [ ] Du kannst jede Zeile in `KitchenDbContext` und `KitchenModule` erklären

---

## Phase 3 — Application-Schicht, API-Endpunkte, Integrationstests

**Ziel:** Services, DTOs, Minimal API, und EF Core gegen eine echte Test-Datenbank prüfen.

### 3.1 DTOs und Interfaces (in `Application/`)

- **Öffentliche DTOs als `record`**, z.B. `public record RecipeDto(Guid Id, string Name, ...)`. Hier zahlen sich Records aus: unveränderlich, Wertgleichheit, eine Zeile.
- **Öffentliche Interfaces:** `IRecipeService` (anlegen, laden, auflisten), `IJobService` (starten, Status abfragen).
- **Implementierungen `internal sealed`**, registriert in `AddKitchenModule` mit `services.AddScoped<IRecipeService, RecipeService>();`.

**Bewusster Stolperstein:** Gibt ein `public` Interface eine `internal` Entity zurück, meldet der Compiler "inconsistent accessibility" (CS0050/CS0051). Das ist die Modulgrenze in Aktion. Lösung: DTO zurückgeben, nie die Entity.

### 3.2 Entity → DTO

Zwei Wege, beide lernen:

| Weg | Wie | Effekt |
|---|---|---|
| Laden, dann umwandeln | `.Include(...)` + eigene `ToDto()`-Extension-Method | Lädt komplette Entities, wandelt im Speicher um |
| Projektion | `.Select(r => new RecipeDto(...))` direkt in der Query | EF erzeugt SQL, das nur die benötigten Spalten holt. `Include` ist dann unnötig |

Lass dir bei beiden das erzeugte SQL anzeigen (Logging, siehe Spickzettel) und vergleiche.

### 3.3 Endpunkte (in `src/SmartHome.Api/Endpoints/`)

| API | Wofür |
|---|---|
| `app.MapGroup("/api/kitchen")` | Gemeinsamer Pfad-Präfix |
| `group.MapGet(...)`, `group.MapPost(...)` | Routen |
| `TypedResults.Ok(...)`, `TypedResults.NotFound()`, `TypedResults.Created(...)` | Typisierte HTTP-Antworten |
| Parameter mit Interface-Typ, z.B. `IRecipeService service` | Wird automatisch per DI injiziert |

Eigene Extension Method `MapKitchenEndpoints(this IEndpointRouteBuilder app)` halten `Program.cs` sauber.

Testen: Die Web-Vorlage hat `SmartHome.Api.http` angelegt. Rider führt `.http`-Dateien direkt aus.

### 3.4 Integrationstests mit echtem Postgres

Paket für das Test-Projekt:
```bash
dotnet add tests/SmartHome.Kitchen.Tests/SmartHome.Kitchen.Tests.csproj package Testcontainers.PostgreSql
```

Testcontainers startet pro Testlauf einen frischen Postgres-Container. Du testest gegen dasselbe System wie in echt.

| Baustein | API |
|---|---|
| Container | `new PostgreSqlBuilder().WithImage("postgres:17").Build()` (gleiche Version wie in `docker-compose.yml`) |
| Starten/Stoppen | `IAsyncLifetime` mit `InitializeAsync` / `DisposeAsync` |
| Verbindung | `container.GetConnectionString()` |
| DbContext für den Test | `new DbContextOptionsBuilder<KitchenDbContext>().UseNpgsql(...).Options` |
| Schema anlegen | `await context.Database.MigrateAsync();` |

### Lernfragen

- Was ist der Unterschied zwischen `AddScoped`, `AddSingleton` und `AddTransient`? Warum ist `DbContext` scoped?
- Was passiert, wenn du bei der "Laden, dann umwandeln"-Variante `Include` vergisst? (Bewusst provozieren.)
- Warum testest du Datenzugriff gegen echtes Postgres statt gegen einen In-Memory-Provider?

### Checkpoint Phase 3

- [ ] Rezept per `POST` anlegen, per `GET` wieder abrufen
- [ ] Job starten, Status abfragen
- [ ] Integrationstest: Rezept speichern, neu laden, Zutaten sind vollständig da

---

## Phase 4 — Inventory-Modul

**Ziel:** Das Muster aus Phase 1–3 wiederholen, schneller. Merken, was schon sitzt.

### Entities

| Entity | Inhalt |
|---|---|
| `Item` | Was ist es: Name, Kategorie (Enum), optional Barcode |
| `StorageLocation` | Wo: Name, optional übergeordneter Ort (`ParentId`) |
| `StockEntry` | Wie viel, wo, wann: `ItemId`, `StorageLocationId`, Menge, Einheit, Kaufdatum, MHD |

### Neue EF-Konzepte

| Konzept | Wo |
|---|---|
| Selbstreferenz (`StorageLocation` → übergeordnete `StorageLocation`) | "Keller → Regal 2 → Fach 3" |
| `DateOnly` | MHD, Kaufdatum (Postgres-Typ `date`) |
| `HasConversion<string>()` | Kategorie lesbar speichern |
| `HasPrecision(...)` | Mengen |
| Check Constraint | Menge darf nicht negativ sein |

### Unterschiede zu Kitchen

- Schema `inventory`, eigene `MigrationsHistoryTable("__EFMigrationsHistory", "inventory")`
- `InternalsVisibleTo` für `SmartHome.Inventory.Tests`
- Paket `Npgsql.EntityFrameworkCore.PostgreSQL` auch hier hinzufügen. Dank Central Package Management automatisch dieselbe Version wie in Kitchen
- Migrations-Befehle mit `--project src/SmartHome.Inventory --context InventoryDbContext`

### Checkpoint Phase 4

- [ ] `\dt inventory.*` zeigt Tabellen und eine **eigene** `__EFMigrationsHistory`
- [ ] Bestand per API anlegen und abfragen
- [ ] Integrationstest für Selbstreferenz (Ort mit Unter-Ort)

---

## Phase 5 — Modulübergreifend: Kitchen fragt Inventory

**Ziel:** Zwei Module zusammenarbeiten lassen, ohne die Grenze zu brechen.

```bash
dotnet add src/SmartHome.Kitchen/SmartHome.Kitchen.csproj reference src/SmartHome.Inventory/SmartHome.Inventory.csproj
```

Kitchen sieht jetzt **nur** das, was Inventory `public` gemacht hat: `IStockService` und dessen DTOs. Inventory darf Kitchen nie referenzieren (der Compiler verbietet Zirkel ohnehin).

### Feature

"Kann ich dieses Rezept kochen?" Kitchen fragt für jede Zutat über `IStockService` den Bestand ab und liefert fehlende Zutaten zurück. Endpunkt z.B. `GET /api/kitchen/recipes/{id}/availability`.

### Verknüpfung Zutat ↔ Artikel

`Ingredient` bekommt optional eine `ItemId` (`Guid?`). **Kein Foreign Key in der Datenbank**, nur ein Wert. Die Tabellen liegen in verschiedenen Schemas und gehören verschiedenen Modulen.

### Lernfragen

- Warum kein FK über Schema- und Modulgrenzen?
- Falls Inventory eines Tages als eigener Service läuft: Was müsstest du in Kitchen ändern? (Antwort: nur die `IStockService`-Implementierung, die dann per HTTP spricht. Kitchens Logik bleibt gleich.)

### Checkpoint Phase 5

- [x] Verfügbarkeits-Endpunkt liefert korrekte fehlende Zutaten
- [x] Integrationstest mit beiden Modulen

---

## Bewusst später

Stand heute: Oberfläche (nur Browser, MAUI ist gestrichen), Kassenzettel-Scan, Allergene, Geräte (simuliert) und Login gibt es.

- **UI:** Blazor-Komponenten in einer Razor Class Library, gehostet von MAUI (Mobile/Desktop) und Blazor (Browser). Erst wenn die API steht.
- **Rechnungs-Scan / OCR** für Inventory
- **Allergene** auf `Item`/`Ingredient`
- **Geräte/Hardware** (`ICookingStepExecutor` mit echter Induktion)
- **Authentifizierung**
- **Microservices:** erst wenn ein Modul wirklich auf anderer Hardware laufen muss

---

## Spickzettel: dotnet ef

Tipp gegen lange Befehle, in `~/.bashrc` (bzw. `~/.zshrc`):

```bash
efk() { dotnet ef "$@" --project src/SmartHome.Kitchen   --startup-project src/SmartHome.Api --context KitchenDbContext; }
efi() { dotnet ef "$@" --project src/SmartHome.Inventory --startup-project src/SmartHome.Api --context InventoryDbContext; }
```

Dann z.B. `efk migrations add AddAllergens --output-dir Data/Migrations`.

| Befehl | Wirkung |
|---|---|
| `migrations add <Name>` | Neue Migration aus dem Unterschied Modell ↔ Snapshot |
| `migrations list` | Alle Migrationen, angewendet oder nicht |
| `migrations remove` | Letzte, **noch nicht angewendete** Migration löschen |
| `migrations script` | SQL aller Migrationen anzeigen |
| `migrations script --idempotent` | SQL, das man gefahrlos mehrfach ausführen kann |
| `database update` | Alle offenen Migrationen anwenden |
| `database update <Name>` | Auf genau diesen Stand zurück- oder vorspringen |
| `database update 0` | Alle Migrationen dieses Contexts zurücknehmen |
| `database drop` | Datenbank löschen (fragt nach) |

Weitere Befehle:

| Befehl | Wirkung |
|---|---|
| `dotnet build` | Alles bauen |
| `dotnet test` | Alle Tests |
| `dotnet run --project src/SmartHome.Api` | Api starten |
| `dotnet watch --project src/SmartHome.Api` | Api starten, bei Codeänderung neu laden |
| `dotnet tool restore` | Lokale Tools (dotnet-ef) nach Clone wiederherstellen |

Erzeugtes SQL im Log sehen: in `appsettings.Development.json` unter `Logging:LogLevel` den Eintrag `"Microsoft.EntityFrameworkCore.Database.Command": "Information"` setzen.

---

## Häufige Fehler

| Fehler | Ursache | Lösung |
|---|---|---|
| `NU1008` | Versionen in `.csproj`, obwohl Central Package Management aktiv ist | `Version` aus `.csproj` entfernen, in `Directory.Packages.props` eintragen |
| "Your startup project doesn't reference Microsoft.EntityFrameworkCore.Design" | `Design`-Paket im falschen Projekt | Paket in `SmartHome.Api` hinzufügen |
| "More than one DbContext was found" | Zwei Contexts, keiner angegeben | `--context` angeben (oder `efk`/`efi` nutzen) |
| "Unable to create a 'DbContext' of type ..." | `AddKitchenModule` nicht in `Program.cs` aufgerufen, Connection-String leer, oder Konstruktor mit `DbContextOptions<T>` fehlt | Diese drei Punkte prüfen |
| Connection-String ist `null` bei `dotnet ef` | Steht nur in einer Environment-Datei, die nicht geladen wird | `dotnet ef ... -- --environment Development` |
| CS0050 / CS0051 "inconsistent accessibility" | `public` Interface gibt `internal` Entity zurück | DTO zurückgeben |
| `dotnet ef`: command not found | Lokales Tool nicht wiederhergestellt | `dotnet tool restore` |
| Connection refused (Port 5432) | Postgres läuft nicht | `docker compose up -d` |
| Navigations-Liste ist leer, obwohl Daten existieren | `Include` vergessen | `Include(...)` oder Projektion mit `Select` |
| `relation "recipes" does not exist` im eigenen SQL | Schema und Groß-/Kleinschreibung | `SELECT * FROM kitchen."Recipes"` (oder snake_case-Konvention nutzen) |
| `NETSDK1226` bei der Api | ASP.NET-Core-Runtime fehlt | `sudo pacman -S aspnet-runtime aspnet-targeting-pack` |
| Rider: kein Autocomplete / keine Quick Doc | Ordner statt Solution geöffnet | `SmartHome.slnx` öffnen |

---

## Wie du Claude Code dabei nutzt

- **Nach Referenz fragen, nicht nach fertigem Code:** "Wie heißt die API für X" statt "schreib mir X".
- **Fehler erklären lassen:** "Was bedeutet dieser Fehler und warum tritt er auf" statt nur den Fix.
- **Gegenlesen lassen:** Erst selbst schreiben, dann "Schau dir meine `KitchenDbContext` an: Was würdest du anders machen und warum?"
- **Lernfragen als Prüfung nutzen:** Beantworte sie selbst und lass dir sagen, ob deine Antwort stimmt.
