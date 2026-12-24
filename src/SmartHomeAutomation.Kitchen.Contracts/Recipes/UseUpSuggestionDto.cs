namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Ein Rezept, das bald ablaufende Lebensmittel verwertet.
// MissingIngredients: so viele andere Zutaten fehlen noch oder reichen nicht. 0 = kann man sofort kochen.
public sealed record UseUpSuggestionDto(
    Guid RecipeId,
    string RecipeName,
    Guid? ImageId,
    IReadOnlyList<ExpiringProductDto> UsesUp,
    int MissingIngredients);

public sealed record ExpiringProductDto(Guid ProductId, string Name, DateOnly BestBefore);
