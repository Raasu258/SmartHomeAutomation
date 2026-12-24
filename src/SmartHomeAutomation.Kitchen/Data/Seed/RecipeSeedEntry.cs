using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Data.Seed;

// Ein Rezept aus recipes.json. Nur Zwischenform zum Deserialisieren, die Validierung machen Recipe & Co.
// Optionale Felder brauchen "= null": Mit RespectRequiredConstructorParameters ist jeder Parameter ohne
// Default Pflicht, auch ein nullable. "?" heißt nur "darf null sein", nicht "darf fehlen".
internal sealed record RecipeSeedEntry(
    string Name,
    string Creator,
    int Servings,
    IReadOnlyList<IngredientSeedEntry> Ingredients,
    IReadOnlyList<CookingStepSeedEntry> Steps,
    string? Description = null);

// Ref: rezeptinterner Name der Zutat, auf den sich die Schritte beziehen.
// ProductKey: der "key" aus products.json, wird über die Map des ProductSeeders zur Product.Id.
internal sealed record IngredientSeedEntry(string Ref, string ProductKey, decimal Amount, MeasuringUnit Unit, string? Note = null);

internal sealed record CookingStepSeedEntry(
    string Name,
    int DurationMinutes,
    IReadOnlyList<StepIngredientSeedEntry> UsedIngredients,
    string? Description = null,
    CookingStepKind Kind = CookingStepKind.Manual,
    int? TargetTemperature = null);

// Die Einheit ist immer die der Zutat, deshalb hier nur die Menge.
internal sealed record StepIngredientSeedEntry(string Ref, decimal Amount);
