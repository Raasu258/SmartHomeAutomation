# Guide: Seed-Daten für Produkte und Rezepte

Stand: 2026-12-24, alles umgesetzt. Ausführen: `POST /api/dev/seed`, siehe [`README.md`](../README.md).

Ziel: Ein Grundbestand an Produkten und Rezepten, der wiederholbar aus zwei JSON-Dateien
in die Datenbank eingespielt werden kann — ohne alles von Hand in der GUI anzulegen.

## Das Problem

Produkte und Rezepte sollen **einmal** definiert sein (in JSON) und dann **zuverlässig und wiederholbar**
in die Datenbank gelangen, auch nach einem `podman compose down -v` oder einem DB-Reset.

## Warum zwei getrennte Seeder statt einem

Die Architektur trennt Inventory und Kitchen strikt (eigenes Schema, `internal` Entities, keine Foreign Keys
übers Modul hinweg). Ein Rezept-Seeder, der direkt `new FoodProduct(...)` aus Kitchen heraus aufruft, würde
diese Grenze durchbrechen. Deshalb:

- **`ProductSeeder`** lebt in Inventory, kennt nur Inventory-Dinge.
- **`RecipeSeeder`** lebt in Kitchen, kennt nur Kitchen-Dinge.
- Die beiden reden nicht direkt miteinander. Nur die API (`SmartHomeAutomation.Api`) darf beide Module
  kennen — genau wie `Program.cs` schon beide Module registriert.

## Der Datenfluss

```
products.json ──► ProductSeeder.SeedAsync() ──► legt Products in Inventory-DB an (Origin = Seed)
                                              └─► gibt zurück: { "pasta": <echte Guid>, "milk": <echte Guid>, ... }

recipes.json ──► RecipeSeeder.SeedAsync(diese Guid-Map) ──► legt Recipes in Kitchen-DB an
                 (löst "productKey": "pasta" über die Map in die echte Guid auf)
```

Der entscheidende Punkt: `recipes.json` kennt **keine** Guids, nur die sprechenden `key`-Strings aus
`products.json` (`"pasta"`, `"milk"`). Erst zur Laufzeit, wenn `ProductSeeder` die Produkte wirklich in der
DB anlegt, entstehen die echten `Guid`s (`Guid.CreateVersion7()` im `Product`-Konstruktor). Diese Zuordnung
(`key → Guid`) ist das **einzige**, was von Inventory nach Kitchen wandert — nicht die Produkte selbst,
nicht die Entities, nur ein `Dictionary<string, Guid>`.

## Die zweite Ebene innerhalb von `RecipeSeeder`: `ref`

Innerhalb eines einzelnen Rezepts gibt es noch ein zweites, kleineres Problem derselben Art:
`Recipe.AddIngredient(...)` erzeugt eine `Ingredient` mit einer **eigenen** Guid (nicht die Produkt-Guid!).
Die Schritte (`steps`) müssen aber wissen, welche *Zutat des Rezepts* sie verwenden — das ist
`StepIngredient.IngredientId`, nicht `ProductId`. Diese Guid existiert erst, nachdem `AddIngredient`
gelaufen ist. Deshalb der lokale `ref`-String in der JSON: Der Seeder merkt sich beim Anlegen jeder Zutat
`ref → Ingredient.Id` in einem **zweiten**, rezeptinternen Dictionary und löst die `steps` erst danach auf.

Zusammengefasst gibt es also zwei Ebenen von "Platzhalter wird zur Laufzeit durch echte Guid ersetzt":

1. **Modulübergreifend:** `productKey` → `Product.Id` (Inventory → Kitchen)
2. **Innerhalb eines Rezepts:** `ref` → `Ingredient.Id` (nur während des Seedens selbst, verlässt die
   Methode nie)

## Anschluss an den Rest der Architektur

- **`Origin = Seed`** setzt der `ProductSeeder`. Solche Produkte lassen sich nur archivieren, nicht löschen.
- **Idempotenz:** Man darf den Seed beliebig oft aufrufen. Produkte erkennt er am Namen, Rezepte an Name und `creator`. Was es
  schon gibt, bleibt unverändert. Eine Änderung in der JSON-Datei kommt deshalb nur in einer Datenbank an, in der der Eintrag
  noch fehlt.
- **Varianten und Barcodes** (`ProductVariant`, `ProductBarcode`) stehen **nicht** in der JSON-Datei. Die entstehen beim Scannen
  oder im Katalog.
- **Maschinenrezepte** stehen dabei: `machineSteps` in `recipes.json`, gleicher `ref` wie bei den Schritten. Was die Felder
  bedeuten: [`machine-recipes.md`](../machine-recipes.md).
- **Demo-Daten** (löschbare Testdaten) sind etwas anderes und noch nicht gebaut. Die Idee steht in
  [`data-strategy.md`](../../vision/data-strategy.md).

## Was der Seeder tut

Reine Übersetzungsarbeit zwischen drei Welten: **JSON** (Text) → **DTOs/Records** (typisierte
Zwischenform zum Deserialisieren) → **Domain-Entities** (echte Objekte über die bestehenden
Konstruktoren/Methoden, die schon alle Validierung enthalten). Es wird keine neue Logik erfunden —
`Recipe.AddIngredient`, `Recipe.AddStep`, der `FoodProduct`-Konstruktor existieren schon und prüfen sich
selbst. Der Seeder ist im Kern eine Schleife über die JSON-Einträge, die diese vorhandenen Bausteine in der
richtigen Reihenfolge aufruft.

## Dateien

```
src/SmartHomeAutomation.SharedKernel/
└── EmbeddedJson.cs                              ✅ liest EmbeddedResource-JSON (beide Seeder)

src/SmartHomeAutomation.Inventory/
├── Data/Seed/products.json                      ✅ angelegt
├── Data/Seed/ProductSeedEntry.cs                ✅ Records zum Deserialisieren
├── Application/Contracts/IProductSeeder.cs      ✅
└── Application/Services/ProductSeeder.cs        ✅

src/SmartHomeAutomation.Kitchen/
├── Data/Seed/recipes.json                       ✅ angelegt
├── Data/Seed/recipes-en.json                    ✅ englische Texte dazu
├── Data/Seed/RecipeSeedEntry.cs                 ✅ Records zum Deserialisieren
├── Application/Contracts/IRecipeSeeder.cs       ✅
└── Application/Services/RecipeSeeder.cs         ✅

src/SmartHomeAutomation.Api/
└── Endpoints/DevEndpoints.cs                    ✅ POST /api/dev/seed, nur in Development gemappt
```

## Etwas ergänzen

1. **Produkt:** Eintrag in `products.json` mit neuem `key` und dem englischen Namen unter `translations`. Alles, was in ein Rezept soll, braucht den Block `food`. Der Seeder prüft
   das nicht.
2. **Rezept:** Eintrag in `recipes.json`. `productKey` verweist auf den `key` des Produkts, `ref` gilt nur innerhalb des Rezepts.
   Die englischen Texte kommen in `recipes-en.json`. Was dort fehlt, nennt `LanguageTests`, aber nur für die Rezepte, die er aufzählt.
3. Api neu bauen, weil die Dateien in die DLL eingebettet sind, dann `POST /api/dev/seed`.

Tippfehler in `productKey` oder `ref` brechen den Seed mit einer Meldung ab, die Rezept und Namen nennt. Danach den Test
`SeedTests` laufen lassen. Er prüft, ob sich alles anlegen lässt, und bei drei Rezepten, ob die Küche sie allein kochen kann.
Ein neues Rezept dort mit einer Zeile ergänzen.
