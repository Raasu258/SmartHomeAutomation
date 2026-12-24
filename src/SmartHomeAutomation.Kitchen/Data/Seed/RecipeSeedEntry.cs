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
    string? Description = null,
    IReadOnlyList<MachineStepSeedEntry>? MachineSteps = null);

// Ref: rezeptinterner Name der Zutat, auf den sich die Schritte beziehen.
// ProductKey: der "key" aus products.json, wird über die Map des ProductSeeders zur Product.Id.
internal sealed record IngredientSeedEntry(string Ref, string ProductKey, decimal Amount, MeasuringUnit Unit, string? Note = null);

internal sealed record CookingStepSeedEntry(
    string Name,
    int DurationMinutes,
    IReadOnlyList<StepIngredientSeedEntry> UsedIngredients,
    string? Description = null);

// Step: Nummer des Rezeptschritts, den er umsetzt. Bedeutung der übrigen Felder: MachineStepInput.
internal sealed record MachineStepSeedEntry(
    MachineStepKind Kind,
    int Step,
    string? Ref = null,
    decimal? Amount = null,
    int? Temperature = null,
    int Seconds = 0,
    int? Power = null,
    string? Instruction = null);

// Die Einheit ist immer die der Zutat, deshalb hier nur die Menge.
internal sealed record StepIngredientSeedEntry(string Ref, decimal Amount);
