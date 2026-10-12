using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

public sealed record RecipeDto(
    Guid Id,
    string Name,
    string? Description,
    int Servings,
    string Creator,
    DateTime CreatedAt,
    TimeSpan CookingTime,
    DietType? Diet,
    IReadOnlyList<Allergen> Allergens,
    bool HasUnknownProducts,
    IReadOnlyList<IngredientDto> Ingredients,
    IReadOnlyList<CookingStepDto> Steps);
