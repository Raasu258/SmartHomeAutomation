namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

// Ersetzt das komplette Rezept inkl. aller Zutaten und Schritte.
public sealed record UpdateRecipeRequest(
    string Name,
    string? Description,
    int Servings,
    IReadOnlyList<IngredientInput> Ingredients,
    IReadOnlyList<CookingStepInput> Steps);
