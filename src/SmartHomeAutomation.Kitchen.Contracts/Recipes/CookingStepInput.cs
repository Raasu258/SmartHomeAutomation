namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Ein Schritt für Menschen. Was eine Maschine wissen muss, steht im Maschinenrezept (SaveMachineRecipeRequest).
// Die Reihenfolge ergibt sich aus der Position in der Liste.
public sealed record CookingStepInput(
    string Name,
    string? Description,
    TimeSpan Duration,
    IReadOnlyList<StepIngredientInput>? UsedIngredients = null);
