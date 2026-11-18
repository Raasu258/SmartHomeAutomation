# Datenstrategie

## Seed-Daten und Demo-Daten
Das sind zwei verschiedene Dinge:

- **Basiskatalog (Seed):** Banane, Mehl, Milch usw. Dauerhaft, wird nicht gelöscht, hat die Herkunft `Seed`.
- **Demo-Daten:** Lagerbestände, Jobs, Testrezepte. Temporär und per Tag löschbar.

## Demo-Daten: Tag und Löschen
Empfohlene Umsetzung (noch nicht gebaut):
- Der Tag ist eine EF-Core-**Shadow-Property** (`DemoTag`), sodass die Domain-Klassen nicht verändert werden. Konfiguriert nur an Aggregate Roots (`Product` als TPH-Wurzel, `StorageLocation`, `Recipe`, `Job`). Kindobjekte wie `Ingredient` und `CookingStep` werden über Kaskadenlöschung entfernt.
- Löschen per `ExecuteDeleteAsync` mit `EF.Property<string?>(e, "DemoTag") == tag`. Reihenfolge: erst Kitchen, dann Inventory. Kitchen verweist per Id auf Produkte (ohne FK über Schemagrenzen), sonst entstehen verwaiste Ids.
- Das Löschen ist hart. Das ist für Dev-Werkzeug in Ordnung, obwohl Produkte sonst archiviert werden.
- Seeder liegen je Modul, weil die Entities `internal` sind und über ihre Konstruktoren validiert erzeugt werden sollen. Ein kleines Interface in `SharedKernel` (`SeedAsync(tag)`, `RemoveAsync(tag)`), nur in Development erreichbar.
- Einschränkung: Von Hand auf Demo-Daten angelegte Objekte (z. B. ein `Job` für ein Demo-Rezept) sind nicht getaggt und bleiben verwaist.
- Alternative, wenn Demo und echte Daten nie gemischt werden: eigene Datenbank, löschen und neu anlegen.

## Herkunft (Filter "extern oder selbst erstellt")
Eine echte Domain-Property, nicht der Shadow-Tag:
- `Origin`-Enum, z. B. `UserCreated`, `Seed`, `External`.
- `ExternalId`, nur bei `External` gesetzt, dient als Upsert-Schlüssel gegen Duplikate beim erneuten Import.
- Offen: Was passiert, wenn ein importiertes Produkt manuell geändert wird? Sonst überschreibt der nächste Import die Änderung.

## Seed-Format
Seed-Daten in JSON als Embedded Resource. Jedes Produkt hat einen stabilen `key` (z. B. `"banana"`). Rezepte verweisen per Key auf Produkte statt per Guid (die Ids sind zufällige Guid v7). So brauchen Seeder keine Ids anderer Module vorab.

## Externe Datenquellen
- **Open Food Facts:** kostenlos, Barcode-Suche, Allergene, Kategorien. Passt zu `BarcodeKind.Gtin`: scannen, lokal nichts gefunden, extern nachfragen, als Vorschlag anzeigen. Gedacht für verpackte Produkte. Lizenz ODbL verlangt Namensnennung.
- **Generische Lebensmittel (USDA FoodData Central, Bundeslebensmittelschlüssel):** liefern vor allem Nährwerte, die `FoodProduct` nicht hat. Für den MVP nicht nötig. Lizenzbedingungen des BLS vor Nutzung selbst prüfen (nicht verifiziert).
- **Rezept-APIs (z. B. TheMealDB):** Freitext-Zutaten, passen nicht zum Modell. Nicht für den MVP.

## Spezialarten und Marken
Seed bleibt generisch ("Milch", nicht eine bestimmte Marke). Ladenspezifische Codes lassen sich über `BarcodeKind.StoreCode` abbilden. Eine Eltern-Kind-Beziehung zwischen Produkten ist für später vorgemerkt und jetzt nicht geplant.
