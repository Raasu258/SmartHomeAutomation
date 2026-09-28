namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

// Die Reihenfolge ergibt sich aus der Position in der Liste.
public sealed record CookingStepInput(
    string Name,
    string? Description,
    TimeSpan Duration,
    IReadOnlyList<StepIngredientInput>? UsedIngredients = null);
