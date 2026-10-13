using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// ImageId: Bild abrufen über GET /api/kitchen/images/{imageId}. Null = kein Bild.
public sealed record RecipeDto(
    Guid Id,
    string Name,
    string? Description,
    int Servings,
    string Creator,
    DateTime CreatedAt,
    Guid? ImageId,
    TimeSpan CookingTime,
    DietType? Diet,
    IReadOnlyList<Allergen> Allergens,
    bool HasUnknownProducts,
    IReadOnlyList<IngredientDto> Ingredients,
    IReadOnlyList<CookingStepDto> Steps);
