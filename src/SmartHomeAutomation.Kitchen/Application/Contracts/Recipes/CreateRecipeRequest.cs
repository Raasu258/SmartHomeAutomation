namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

public sealed record CreateRecipeRequest(
    string Name,
    string? Description,
    int Servings,
    string Creator,
    IReadOnlyList<IngredientInput> Ingredients,
    IReadOnlyList<CookingStepInput> Steps);
