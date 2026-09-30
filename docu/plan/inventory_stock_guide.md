# Guide: Vorrat im Inventory-Modul

Stand: 2026-09-30. Ziel: Lagerorte, Bestand (Chargen mit MHD), Verbrauchen, Barcodes pro Artikel, Standardkatalog.

## Entscheidungen (fest)

- **Produkt = allgemein** („Passierte Tomaten“). Barcodes sind konkrete Artikel und hängen als `ProductBarcode`
  (Code, Packungsgröße, Marke) am Produkt. `Product.Barcode` fällt weg.
- **Bestand immer in der `DefaultUnit` des Produkts.** g↔kg und ml↔l werden bei der Eingabe umgerechnet,
  alles andere wird abgelehnt.
- **Verbrauchen, Entsorgen, Korrigieren sind getrennte Operationen**, auch wenn am Ende immer die Menge sinkt.
- Barcodes werden **nicht** nach Lebensmittel/Nicht-Lebensmittel getrennt. Laden-Codes (Präfix 20–29) werden abgelehnt.

## Reihenfolge und Aufteilung

| # | Aufgabe | Wer |
|---|---|---|
| 1 | `ProductBarcode` + Migration + `GET /api/inventory/barcodes/{code}` | Claude, du reviewst |
| 2 | `StorageLocation` anlegen, auflisten, ändern, löschen | ✅ Claude als Musterlösung, du liest nach |
| 3 | `StockEntry` einlagern + auflisten, Umrechnung der Einheiten | Claude, du reviewst |
| 4 | **Verbrauchen (zuerst ablaufende Charge zuerst) + Unit-Tests** | ✍️ du |
| 5 | Entsorgen, Korrigieren, Standardkatalog (Seeder), UI-Seiten | Claude, du reviewst |

Review heißt: Diff lesen, zu jeder unklaren Stelle „warum?“ fragen, erst dann committen.

---

## Checkliste für jedes Feature

Immer dieselbe Reihenfolge, Vorlage ist jeweils das Produkt:

1. **Domain:** Entity mit Regeln → `Inventory/Domain/Entities/Product.cs`
2. **Data:** Configuration + `DbSet` + Migration → `Inventory/Data/Configurations/ProductConfiguration.cs`
3. **Contracts:** DTO + Request-Records → `Inventory.Contracts/Products/`
4. **Application:** Interface + Service + Mapping, im Modul registrieren → `IProductCatalog.cs`, `ProductCatalog.cs`, `InventoryModule.cs`
5. **Api:** Endpunkte + in `Program.cs` mappen → `Api/Endpoints/ProductEndpoints.cs`
6. **Ausprobieren:** `http://localhost:8080/scalar`

Migration anlegen (vom Repo-Root aus), dann die erzeugte Datei **lesen**, bevor du sie anwendest:

```bash
dotnet ef migrations add <Name> \
  --project src/SmartHomeAutomation.Inventory \
  --startup-project src/SmartHomeAutomation.Api \
  --context InventoryDbContext \
  --output-dir Data/Migrations
```

Im Development-Modus migriert die Api beim Start selbst.

**Fertig ist ein Schritt, wenn** `dotnet build` grün ist (Warnungen = Fehler), die Migration gelesen wurde,
jeder Endpunkt in Scalar einmal durchgeklickt wurde (auch die Fehlerfälle) und der Stand committet ist.

**Wenn du hängst:** Nach 20 Minuten ohne Fortschritt fragen. Den Fehler oder die Frage mitschicken
und dazu sagen, was du erwartet hast. Du bekommst dann Hinweise in Stufen: Konzept → API-Name → Signatur.

---

## Eine Entity entwerfen: sechs Fragen

Beantworte die Fragen der Reihe nach. Jede Antwort ergibt ein bestimmtes Stück Code.

| # | Frage | Wird zu |
|---|---|---|
| 1 | Was ist es, in **einem** Satz? | Klassenname + Kommentar. Was nicht in den Satz passt, gehört woandershin. |
| 2 | Woran erkenne ich es wieder? | `Guid Id` (im Repo immer `Guid.CreateVersion7()`) |
| 3 | Was **muss** man wissen, damit es sinnvoll existiert? | Konstruktor-Parameter |
| 4 | Was darf sich später ändern, und wie heißt das fachlich? | Methoden (`Rename`, `Archive`), Properties mit `private set` |
| 5 | Welche Regeln gelten **immer** für ein einzelnes Objekt? | Prüfungen in Konstruktor/Methoden, Konstanten wie `MaxNameLength` |
| 6 | Welche Regeln betreffen **mehrere** Objekte? | Service + DB-Index, nicht die Entity (z. B. „Name eindeutig“) |

Dazu kommt immer ein privater, parameterloser Konstruktor für EF.

**Welche Properties?** Geh vom Bildschirm bzw. Endpunkt aus: Was muss dort angezeigt oder gefiltert werden?
Nur das kommt rein. Eine Property später zu ergänzen kostet eine kleine Migration, also fang lieber mit zu wenig an.

---

## ✅ Aufgabe 2: `StorageLocation` (Musterlösung zum Nachlesen)

Fertig und getestet. Lies die Dateien in der Reihenfolge der Checkliste oben und vergleiche jede mit der
Produkt-Variante. Die Punkte unten beschreiben, was drinsteckt.

**✍️ Deine Übung danach:** Sobald es `StockEntry` gibt, soll `DeleteAsync` eine `ConflictException` werfen,
wenn an dem Ort noch Bestand liegt (Kommentar im `StorageLocationService`). Das ist eine kleine Änderung,
die du selbst durch Service und Endpunkt verfolgst (welcher Statuscode kommt an, und warum?).

Das ist ein kleines Feature ohne Beziehungen. Es geht darum, das Muster einmal selbst durch alle Schichten zu bauen.

**Domain** `Domain/Entities/StorageLocation.cs` ✅ fertig (Id, Name, `Kind` als `StorageKind`-Enum, `Rename`, `ChangeKind`)

**Data**
- `StorageLocationConfiguration : IEntityTypeConfiguration<StorageLocation>`:
  `ValueGeneratedNever()` für die Id, `HasMaxLength` für den Namen, Unique-Index auf `Name`,
  `Kind` als String speichern (`HasConversion<string>()`, siehe `DefaultUnit` in `ProductConfiguration`)
- `DbSet<StorageLocation> StorageLocations` in `InventoryDbContext`
- Migration `AddStorageLocations`

**Contracts** `Inventory.Contracts/StorageLocations/`
- `StorageLocationDto(Guid Id, string Name, StorageKind Kind)`, `CreateStorageLocationRequest(string Name, StorageKind Kind)`,
  `UpdateStorageLocationRequest(string Name, StorageKind Kind)`

**Application**
- `IStorageLocationService`: `GetAllAsync`, `CreateAsync`, `UpdateAsync` (→ `null` wenn nicht gefunden),
  `DeleteAsync` (→ `bool`). Alle nehmen ein `CancellationToken ct = default`.
- Doppelter Name → `ConflictException` (wie `EnsureUniqueAsync` in `ProductCatalog`)
- `ToDto()`-Mapping, `services.AddScoped<…>()` in `InventoryModule`

**Api** `Endpoints/StorageLocationEndpoints.cs`
- `MapGroup("/api/inventory/locations")`: `GET /`, `POST /`, `PUT /{id:guid}`, `DELETE /{id:guid}`
- `TypedResults` + `Results<…>` wie bei den Produkten, danach `app.MapStorageLocationEndpoints()` in `Program.cs`

**Fehlerfälle zum Testen:** leerer Name → 400, doppelter Name → 409, unbekannte Id → 404.

**Denkfrage:** Was soll `DELETE` tun, wenn noch Bestand an diesem Ort liegt? (Das kommt nach Aufgabe 3 dazu.)

---

## ✍️ Aufgabe 4: Verbrauchen, zuerst ablaufende Charge zuerst

Das ist die eigentliche Domänenlogik. Nach Aufgabe 3 gibt es `StockEntry` mit `Quantity`, `BestBefore` (`DateOnly?`)
und `PurchasedAt`.

**Konzept.** „300 g Mehl verbraucht“ zieht zuerst von der Charge ab, die am frühesten abläuft, dann von der nächsten.
Chargen ohne MHD kommen zuletzt dran. Bei gleichem MHD geht die ältere Charge vor. Leere Chargen werden gelöscht.
Reicht der gesamte Bestand nicht, wird **nichts** abgezogen und eine `ConflictException` geworfen.

**Aufbau.** Trenne die Logik von der Datenbank, damit du sie ohne DB testen kannst:
1. In `StockEntry`: `public decimal Consume(decimal amount)` zieht höchstens den vorhandenen Bestand ab
   und gibt zurück, wie viel tatsächlich abgezogen wurde. Prüfe dabei, dass `amount > 0` ist.
2. Eine reine Funktion, z. B. `internal static class StockConsumption` mit
   `static void Consume(IReadOnlyList<StockEntry> entries, decimal amount)`: Summe prüfen, sortieren, der Reihe nach abziehen.
3. Service `ConsumeAsync(Guid productId, decimal amount, MeasuringUnit unit, CancellationToken ct)`:
   Chargen des Produkts laden, Einheit umrechnen (Helfer aus Aufgabe 3), Schritt 2 aufrufen,
   leere Chargen mit `RemoveRange` löschen, einmal `SaveChangesAsync` aufrufen.
4. Endpunkt `POST /api/inventory/products/{id:guid}/consume` mit `ConsumeStockRequest(decimal Amount, MeasuringUnit Unit)`
   → 204 / 404 / 409

**API-Hinweise.** Sortieren mit `OrderBy(e => e.BestBefore is null).ThenBy(e => e.BestBefore).ThenBy(e => e.PurchasedAt)`.
Das `is null` sortiert `false` vor `true`, dadurch landen Chargen ohne MHD hinten. Außerdem `Sum`, `Math.Min`.

**Unit-Tests** in `tests/SmartHomeAutomation.Inventory.Tests` (xUnit, `[Fact]`, `Assert.Equal`, `Assert.Throws<T>`), ohne DB:
- eine Charge, Teilverbrauch → Restmenge stimmt
- zwei Chargen, die mit dem früheren MHD wird zuerst geleert
- Verbrauch über zwei Chargen hinweg
- Charge ohne MHD kommt zuletzt dran
- zu wenig Bestand → `ConflictException`, **keine** Charge verändert
- `amount <= 0` → `ArgumentOutOfRangeException`

Tipp: Schreib zuerst die Tests, dann den Code. Die Fälle oben sind deine Spezifikation.

---

## Parkplatz: Ideen für später

Frage vor jeder neuen Idee: **Ändert sie die Daten, die ich *jetzt* speichere?** Nein → hierher.

- Räume und Positionen (Küche → Kühlschrank → Gemüsefach). Bis dahin reicht der Name, z. B. „Keller – Regal“.
- Lagerbedingungen (Temperatur, Beschreibung) pro Lagerort
- `ProductBarcode` + Suche per Barcode, Kamera-Scan, OpenFoodFacts
- Standardkatalog per Seeder
- Supermarkt / Preis beim Einlagern
- Historie aller Bestandsbewegungen (`StockMovement`)
