namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Die Reihenfolge ergibt sich aus der Position in der Liste.
// TargetTemperature in °C, nur bei Kind = Heat.
public sealed record CookingStepInput(
    string Name,
    string? Description,
    TimeSpan Duration,
    IReadOnlyList<StepIngredientInput>? UsedIngredients = null,
    CookingStepKind Kind = CookingStepKind.Manual,
    int? TargetTemperature = null);
