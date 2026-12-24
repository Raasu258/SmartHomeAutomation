# Guide: Vorrat im Inventory-Modul

Stand: 2026-12-24. Ziel: Lagerorte, Bestand (Chargen mit MHD), Verbrauchen, Barcodes pro Artikel, Standardkatalog.

## Entscheidungen (fest)

- **Produkt = allgemein** („Passierte Tomaten“). Eine konkrete Packung ist eine `ProductVariant` (Name, Packungsgröße, Marke).
  An ihr hängen die Barcodes (`ProductBarcode`) und die Texte vom Kassenzettel (`ProductReceiptAlias`).
  Bestand, Rezepte und Mindestbestand gehören zum Produkt, nicht zur Variante.
- **Bestand immer in der `DefaultUnit` des Produkts.** g↔kg und ml↔l werden bei der Eingabe umgerechnet,
  alles andere wird abgelehnt.
- **Verbrauchen, Entsorgen, Korrigieren sind getrennte Operationen**, auch wenn am Ende immer die Menge sinkt.
- Barcodes werden **nicht** nach Lebensmittel/Nicht-Lebensmittel getrennt.
- **Zwei Arten von Barcodes:** ohne Laden = GTIN (Normalfall, Prüfziffer wird geprüft, gilt weltweit),
  mit Laden (`Store`) = laden-interner Code (z. B. Präfix 20–29), gilt nur dort. Ein GTIN mit Laden und ein
  interner Code ohne Laden werden abgelehnt. Eindeutig ist `(Code, StoreId)`.
- Laden-Codes mit Preis/Gewicht im Code ändern sich bei jedem Kauf. Die zu zerlegen (Muster pro Laden) ist ein späteres Feature.
- **Einheiten umrechnen** (`MeasuringUnitConversion` in Inventory.Contracts): Masse g/kg, Volumen ml/l/TL (5 ml)/EL (15 ml),
  Stück für sich. „Prise“ ist eine Schätzung und passt zu jedem Produkt, wird aber nie umgerechnet.
  Rezept-Zutaten müssen sich in die `DefaultUnit` des Produkts umrechnen lassen. Ändert sich die `DefaultUnit`,
  wandern die Packungsgrößen der Varianten mit (500 g → 0,5 kg) oder werden geleert, wenn es nicht geht.
- **Mengen** haben höchstens 3 Nachkommastellen und sind > 0 (`Quantity` im SharedKernel, Spalten `numeric(10,3)`).
- **Namen ohne Groß-/Kleinschreibung eindeutig** (Produkte, Lagerorte, Läden): ICU-Collation `case_insensitive`
  in `public`. Folge: `LIKE` geht auf diesen Spalten nicht, Suche läuft im Client.
- **Standard-Lagerort am Produkt ist optional.** Lagerort löschen → Produkte bleiben, Feld wird leer (`ON DELETE SET NULL`).
- **Lager global abschaltbar** (`inventory."Settings"`, eine Zeile, `StorageEnabled`). Nur Anzeige: Wer nur Rezepte
  nutzt, sieht keine Lagerorte. Daten bleiben erhalten, die API nimmt sie weiter an.
- **Bilder für Produkte und Rezepte** liegen in der Datenbank, je Modul eine Tabelle `Images`
  (`inventory."Images"`, `kitchen."Images"`, Klasse `StoredImage` im SharedKernel). Kein eigener Dateispeicher,
  damit Backup = DB-Backup bleibt. Pro Bild zwei WebP-Varianten: groß (≤1280 px) und Vorschau (256×256, Ausschnitt
  per `Interesting.Attention`). Metadaten (EXIF, GPS) werden entfernt, die Ausrichtung vorher angewendet.
- **Bilder sind unveränderlich:** Neues Bild = neue Id, das alte wird in derselben Transaktion gelöscht. Deshalb darf
  der Browser sie ein Jahr cachen (`Cache-Control: immutable`). Produkt/Rezept löschen → Bild weg (`ON DELETE SET NULL`
  am Fremdschlüssel, das Bild selbst löscht der Service).
- **Bildverarbeitung mit NetVips** (libvips, MIT), nicht ImageSharp: ImageSharp 4 verlangt einen Lizenzschlüssel
  (Build bricht ohne ab), 3.x hat bekannte Sicherheitslücken. Erlaubt sind nur JPEG, PNG, WebP und GIF; max. 10 MB
  Upload und 50 Megapixel (geprüft am Header, bevor dekodiert wird). Kaputte/abgeschnittene Dateien → 400.
- **Die UI verkleinert vor dem Upload** (`RequestImageFileAsync`, max. 1600 px): Handyfotos mit 5–10 MB werden so
  zu ein paar hundert KB, das spart Upload-Zeit im WLAN. Der Server verlässt sich darauf aber nicht.

## Reihenfolge und Aufteilung

| # | Aufgabe | Wer |
|---|---|---|
| 1 | ✅ `Store` + `ProductBarcode` + Migration, inzwischen mit `ProductVariant` dazwischen. Abfrage: `GET /api/inventory/barcodes/scan/{code}` | Claude, du reviewst |
| 2 | ✅ `StorageLocation` anlegen, auflisten, ändern, löschen | Claude als Musterlösung, du liest nach |
| 3 | ✅ `StockEntry` einlagern + auflisten, Umrechnung der Einheiten, Seite „Bestand“ | Claude, du reviewst |
| 4 | ✅ Verbrauchen (zuerst ablaufende Charge zuerst) + Unit-Tests | fertig |
| 5 | ✅ Entsorgen, Korrigieren, Standardkatalog (Seeder), UI-Seiten | Claude, du reviewst |
| 6 | ✅ Reservieren für laufende Jobs | Claude, du reviewst |
| 7 | ✅ Verlauf | Claude, du reviewst |
| 8 | ✅ Mindestbestand und Einkaufsliste | Claude, du reviewst |

Review heißt: Diff lesen, zu jeder unklaren Stelle „warum?“ fragen, erst dann committen.

---

## Checkliste für jedes Feature

Immer dieselbe Reihenfolge, Vorlage ist jeweils das Produkt:

1. **Domain:** Entity mit Regeln → `Inventory/Domain/Entities/Product.cs`
2. **Data:** Configuration + `DbSet` + Migration → `Inventory/Data/Configurations/ProductConfiguration.cs`
3. **Contracts:** DTO + Request-Records → `Inventory.Contracts/Products/`
4. **Application:** Interface + Service + Mapping, im Modul registrieren → `IProductCatalog.cs`, `ProductCatalog.cs`, `InventoryModule.cs`
5. **Api:** Endpunkte + in `Program.cs` mappen → `Api/Endpoints/ProductEndpoints.cs`
6. **Ausprobieren:** `http://localhost:8080/scalar` (braucht die Entwicklungsdatei) oder `http://localhost:5055/scalar` aus Rider
7. **UI:** Aufruf + Seite oder Dialog → `UI/Api/ProductsApi.cs`, `UI/Pages/ProductsPage.razor`, `UI/Components/ProductDialog.razor`
8. **Texte:** in `T("…")` setzen und in `en.json` übersetzen → [`languages.md`](../languages.md)
9. **Tests:** Regeln in `Inventory.Tests`, der ganze Weg in `Api.Tests/Integration` → [`development.md`](../development.md)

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

**Zum Nachverfolgen:** `DeleteAsync` wirft eine `ConflictException`, wenn an dem Ort noch Bestand liegt. Verfolge sie
durch Service und Endpunkt: Welcher Statuscode kommt an, und wo wird er festgelegt?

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

---

## ✅ Aufgabe 4: Verbrauchen, zuerst ablaufende Charge zuerst

Fertig. Der Text ist die ursprüngliche Aufgabe. Seitdem kam dazu, dass Reserviertes liegen bleibt (Aufgabe 6) und jede
Entnahme im Verlauf steht (Aufgabe 7).

Das ist die eigentliche Domänenlogik. Nach Aufgabe 3 gibt es `StockEntry` mit `Amount`, `BestBefore` (`DateOnly?`)
und `StockedAt`. (`Amount` statt `Quantity`, weil eine Property `Quantity` die Klasse `Quantity` aus dem SharedKernel verdecken würde.)

**Konzept.** „300 g Mehl verbraucht“ zieht zuerst von der Charge ab, die am frühesten abläuft, dann von der nächsten.
Chargen ohne MHD kommen zuletzt dran. Bei gleichem MHD geht die ältere Charge vor. Leere Chargen werden gelöscht.
Reicht der gesamte Bestand nicht, wird **nichts** abgezogen und eine `ConflictException` geworfen.

**Aufbau.** Trenne die Logik von der Datenbank, damit du sie ohne DB testen kannst:
1. In `StockEntry`: `public decimal Consume(decimal amount)` zieht höchstens den vorhandenen Bestand ab
   und gibt zurück, wie viel tatsächlich abgezogen wurde. Prüfe dabei, dass `amount > 0` ist.
2. Eine reine Funktion, z. B. `internal static class StockConsumption` mit
   `static void Consume(IReadOnlyList<StockEntry> entries, decimal amount)`: Summe prüfen, sortieren, der Reihe nach abziehen.
3. Service `ConsumeAsync(Guid productId, decimal amount, MeasuringUnit unit, CancellationToken ct)`:
   Chargen des Produkts laden, Einheit umrechnen (`StockService.ToDefaultUnit` aus Aufgabe 3), Schritt 2 aufrufen,
   leere Chargen mit `RemoveRange` löschen, einmal `SaveChangesAsync` aufrufen.
4. Endpunkt `POST /api/inventory/products/{id:guid}/consume` mit `ConsumeStockRequest(decimal Amount, MeasuringUnit Unit)`
   → 204 / 404 / 409

**API-Hinweise.** Sortieren mit `OrderBy(e => e.BestBefore is null).ThenBy(e => e.BestBefore).ThenBy(e => e.StockedAt)`.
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

## ✅ Aufgabe 6: Reservieren für laufende Jobs

**Idee.** Startet ein Job, gehören ihm seine Zutaten. Sie liegen noch im Regal, aber niemand anderes darf sie nehmen.
Abgebucht wird erst am Ende.

```
            Start                    Fertig
Geplant ───────────► Läuft ───────────────────► Fertig        alles Reservierte abbuchen
   │              reserviert │
   │ Absagen                 │ Abbrechen (was ist verloren?)
   ▼                         ▼
Abgesagt                 Abgebrochen                          nur Verluste abbuchen, Rest ist wieder frei
```

**Beispiel.** 1000 g Mehl, der Job braucht 300 g.

| Schritt | Bestand | reserviert | frei |
|---|---|---|---|
| vorher | 1000 | 0 | 1000 |
| gestartet | 1000 | 300 | 700 |
| fertig | 700 | 0 | 700 |
| *oder* abgebrochen, 50 g verloren | 950 | 0 | 950 |

**Wo steht was?** In dieser Reihenfolge lesen:

1. `Kitchen/Domain/Entities/Job.cs` → `ChangeStatus`: alle erlaubten Wechsel an einer Stelle.
2. `Kitchen/Application/Services/JobService.cs` → `ChangeStatusAsync`: erst Status prüfen, dann Bestand, dann speichern.
3. `Inventory/Application/Contracts/IStockReservationService.cs` → was Inventory anderen Modulen anbietet.
4. `Inventory/Application/Services/StockReservationService.cs` → reservieren und auflösen.
5. `Inventory/Domain/StockConsumption.cs` → `EnsureFree`: die eine Regel, die Reserviertes schützt.
6. `tests/…Api.Tests/Integration/StockAndJobTests.cs` → jeder Fall als Beispiel.

**Entscheidungen**

- **Reserviert wird eine Menge, keine Charge.** Welche Charge es trifft, entscheidet sich beim Abbuchen (früheres MHD zuerst).
- **Fehlt etwas, startet der Job nicht** (409). Die Meldung nennt alles, was fehlt. Prisen zählen nicht.
- **Lager ausgeschaltet** (Einstellungen): Jobs laufen ohne Bestand, es wird nichts reserviert.
- **Inventory kennt keine Jobs**, nur eine `OwnerId`. Sonst würden sich die Module gegenseitig brauchen.
- **Zwei Module, zwei Transaktionen.** Fällt der Server genau dazwischen aus, drückt man den Knopf noch einmal. Ohne
  Reservierung gibt es nichts mehr abzubuchen, deshalb wird nichts doppelt gezählt (Test `SettlingTwice_ConsumesOnlyOnce`).
- **`StockLock`**: Alles, was Bestand verringert, läuft nacheinander. Sonst nehmen zwei Handys gleichzeitig dieselbe letzte Packung.
  Der Test `ConcurrentConsume_NeverTakesMoreThanAvailable` schlägt ohne die Sperre fehl.
- **Nur geplante Jobs lassen sich ändern.** Laufende muss man erst beenden, bevor man sie löschen kann.

---

## ✅ Aufgabe 7: Verlauf

**Idee.** `StockEntry` sagt, was *jetzt* da ist. `StockMovement` sagt, wie es dazu kam: +1000 g eingelagert, −300 g verbraucht
(Job Abendessen), −50 g weggeworfen. Alle Zeilen eines Produkts zusammengezählt ergeben den Bestand.

**Warum jetzt schon?** "Wie viel Milch brauchen wir pro Woche?" und "Was werfen wir weg?" lassen sich nur beantworten, wenn
von Anfang an mitgeschrieben wurde.

**Die eine Regel:** Wer Bestand ändert, schreibt selbst eine Zeile. Das sind `StockService`, `StockReservationService` und
`ReceiptService`. Der Test `EveryChange_IsRecorded_AndSumsUpToTheStock` schlägt an, wenn eine Stelle es vergisst.

---

## ✅ Aufgabe 8: Mindestbestand und Einkaufsliste

```
zu kaufen = Bedarf geplanter Jobs (nächste 14 Tage) + Mindestbestand − freier Bestand
```

**Beispiel.** 100 g Mehl da, Mindestbestand 200 g, geplanter Job braucht 300 g → 300 + 200 − 100 = **400 g** kaufen.

1. `Kitchen/Application/ShoppingPlanner.cs` → die Rechnung, ohne Datenbank.
2. `Kitchen/Application/Services/ShoppingListService.cs` → gleicht die Liste bei jedem Abruf damit ab.
3. `Kitchen/Domain/Entities/ShoppingItem.cs` → eine Zeile: freier Text oder berechnet.

**Entscheidungen**

- **Berechnete Zeilen verschwinden von selbst**, sobald die Ware eingelagert ist. Abhaken heißt nur "liegt im Wagen".
  Löschen geht deshalb nicht, sie kämen sofort zurück.
- **Laufende Jobs zählen nicht mit.** Ihre Ware ist reserviert und fehlt schon beim freien Bestand.
- **Liegt in Kitchen, nicht in Inventory:** Die Liste braucht Jobs *und* Bestand, und nur Kitchen darf beides kennen.
- **"Immer verfügbar"** am Produkt für Leitungswasser: wird nie reserviert, nie eingekauft, fehlt nie.

---

## Parkplatz: Ideen für später

Frage vor jeder neuen Idee: **Ändert sie die Daten, die ich *jetzt* speichere?** Nein → hierher.

- Räume und Positionen (Küche → Kühlschrank → Gemüsefach). Bis dahin reicht der Name, z. B. „Keller – Regal“.
- Lagerbedingungen (Temperatur, Beschreibung) pro Lagerort
- Antworten von Open Food Facts zwischenspeichern. Bekannte Barcodes kommen schon jetzt aus der eigenen Datenbank, nur
  unbekannte werden dort nachgefragt.
- Preis und Laden beim Einlagern merken. Der Kassenzettel-Scan liest den Preis schon, gespeichert wird er nicht. Hier ist die
  Antwort auf die Frage oben "Ja": Preise von heute lassen sich später nicht nachholen.
- Live-Updates zwischen Geräten (SignalR): Produkt auf dem Handy angelegt → Liste am Tablet aktualisiert sich von selbst.
  Bis dahin lädt jede Seite beim Öffnen und nach jedem Dialog neu.
- Läden auf eine eigene Seite verschieben (Läden gehören zu Barcodes, nicht zum Lager)
