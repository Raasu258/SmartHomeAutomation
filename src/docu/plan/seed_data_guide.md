# Guide: Seed-Daten für Produkte und Rezepte

Stand: 2026-11-20. Ziel: Ein Grundbestand an Produkten und Rezepten, der wiederholbar aus zwei JSON-Dateien
in die Datenbank eingespielt werden kann — ohne alles von Hand in der GUI anzulegen.

## Das Problem

Produkte und Rezepte sollen **einmal** definiert sein (in JSON) und dann **zuverlässig und wiederholbar**
in die Datenbank gelangen, auch nach einem `docker compose down -v` oder einem DB-Reset.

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

- **`Origin = Seed`**, den `ProductSeeder` setzt, ist derselbe Wert wie in `Product.cs`. Er sorgt dafür,
  dass diese Katalog-Produkte nicht versehentlich gelöscht werden und in der GUI als "Standard" erkennbar
  sind.
- **Idempotenz** (schon existierende Produkte beim erneuten Seeden nicht duplizieren) ist nötig, weil der
  Seed-Endpoint vermutlich öfter aufgerufen wird — bei DB-Reset, nach Migrationen, zum Testen.
- **`ProductBarcode`** (ladenspezifische Varianten wie "Rewe Tomaten 250g") taucht hier **nicht** auf —
  Varianten sind ein GUI-Feature für später, keine Seed-Aufgabe.
- **Demo-Tag** (löschbare Testdaten) ist etwas anderes als dieser Seed: Seed-Produkte/Rezepte bleiben
  dauerhaft, Demo-Daten sind temporär. Beide Mechanismen leben nebeneinander, berühren sich aber nicht.

## Die eigentliche Aufgabe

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
├── Data/Seed/RecipeSeedEntry.cs                 ✅ Records zum Deserialisieren
├── Application/Contracts/IRecipeSeeder.cs       ✅
└── Application/Services/RecipeSeeder.cs         ✅

src/SmartHomeAutomation.Api/
└── Endpoints/DevSeedEndpoints.cs                ✅ POST /api/dev/seed, nur in Development gemappt
```

Reihenfolge beim Schreiben: zuerst die Deserialisierungs-Records (`SeedProductEntry` usw.), dann
`ProductSeeder`, dann die Records für `recipes.json`, dann `RecipeSeeder`, zuletzt der Endpoint, der beide
in der richtigen Reihenfolge aufruft (Inventory vor Kitchen).
