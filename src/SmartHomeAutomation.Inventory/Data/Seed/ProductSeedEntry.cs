using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Inventory.Data.Seed;

// Ein Eintrag aus products.json. Nur Zwischenform zum Deserialisieren, die Validierung machen die Entity-Konstruktoren.
// Key: sprechender Platzhalter ("pasta"), über den recipes.json auf das Produkt verweist. Landet nicht in der DB.
// Optionale Felder brauchen "= null", sonst gelten sie wegen RespectRequiredConstructorParameters als Pflicht.
internal sealed record ProductSeedEntry(
    string Key, string Name, MeasuringUnit DefaultUnit, FoodSeedEntry? Food = null, bool IsAlwaysAvailable = false,
    IReadOnlyDictionary<string, string>? Translations = null);

// null/fehlend bei "food" = kein Lebensmittel (Spülmittel), wird dann ein einfaches Product.
internal sealed record FoodSeedEntry(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen>? Allergens = null, DosingKind? Dosing = null);
