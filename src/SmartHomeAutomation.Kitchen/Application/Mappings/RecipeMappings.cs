using SmartHomeAutomation.Inventory.Application.Contracts.Products;
using SmartHomeAutomation.Inventory.Domain.Helper;
using SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Mappings;

internal static class RecipeMappings
{
    // Wird ein Produkt nicht mehr im Katalog gefunden, zeigen wir das statt abzustürzen.
    private const string UnknownProductName = "(unbekanntes Produkt)";

    // Erwartet ein Recipe mit geladenen Ingredients und CookingSteps (inkl. UsedIngredients)
    // sowie die zugehörigen Produkte aus dem Inventory-Katalog.
    public static RecipeDto ToDto(this Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var ingredientsById = recipe.Ingredients.ToDictionary(i => i.Id);
        var foods = recipe.Ingredients
            .Select(i => products.GetValueOrDefault(i.ProductId)?.Food)
            .OfType<FoodDetailsDto>()
            .ToList();

        return new RecipeDto(
            recipe.Id,
            recipe.Name,
            recipe.Description,
            recipe.Servings,
            recipe.Creator,
            recipe.CreatedAt,
            recipe.CookingTime,
            Diet(foods),
            foods.SelectMany(f => f.Allergens).Distinct().Order().ToList(),
            recipe.Ingredients.Select(i => i.ToDto(products)).ToList(),
            recipe.CookingSteps.OrderBy(s => s.Order).Select(s => s.ToDto(ingredientsById, products)).ToList());
    }

    // Die "schwächste" Zutat bestimmt die Ernährungsform (DietType ist aufsteigend sortiert).
    // Ohne Zutaten gibt es keine Aussage.
    private static DietType? Diet(IReadOnlyList<FoodDetailsDto> foods) =>
        foods.Count == 0 ? null : foods.Min(f => f.Diet);

    private static IngredientDto ToDto(this Ingredient ingredient, IReadOnlyDictionary<Guid, ProductDto> products) => new(
        ingredient.Id,
        ingredient.ProductId,
        products.GetValueOrDefault(ingredient.ProductId)?.Name ?? UnknownProductName,
        ingredient.Amount,
        ingredient.Unit,
        ingredient.Note);

    private static CookingStepDto ToDto(
        this CookingStep step,
        IReadOnlyDictionary<Guid, Ingredient> ingredientsById,
        IReadOnlyDictionary<Guid, ProductDto> products) => new(
        step.Id,
        step.Order,
        step.Name,
        step.Description,
        step.Duration,
        step.UsedIngredients
            .Select(u =>
            {
                var ingredient = ingredientsById[u.IngredientId];
                var name = products.GetValueOrDefault(ingredient.ProductId)?.Name ?? UnknownProductName;
                return new StepIngredientDto(u.IngredientId, name, u.Amount, ingredient.Unit);
            })
            .ToList());
}
