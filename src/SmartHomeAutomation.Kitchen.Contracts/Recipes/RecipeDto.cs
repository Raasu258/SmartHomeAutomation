using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// ImageId: Bild abrufen über GET /api/kitchen/images/{imageId}. Null = kein Bild.
// Revision: steigt, wenn sich etwas ändert, das fürs Kochen zählt. MachineRecipe null = es gibt noch keins, alles ist Handarbeit.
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
    IReadOnlyList<CookingStepDto> Steps,
    int Revision,
    MachineRecipeDto? MachineRecipe);
