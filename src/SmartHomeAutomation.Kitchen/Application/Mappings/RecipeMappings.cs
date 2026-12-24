using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Mappings;

internal static class RecipeMappings
{
    // Wird ein Produkt nicht mehr im Katalog gefunden, zeigen wir das statt abzustürzen.
    public const string UnknownProductName = "(unbekanntes Produkt)";

    // Erwartet ein Recipe mit geladenen Ingredients und CookingSteps (inkl. UsedIngredients)
    // sowie die zugehörigen Produkte aus dem Inventory-Katalog.
    public static RecipeDto ToDto(this Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var ingredientsById = recipe.Ingredients.ToDictionary(i => i.Id);
        var foods = recipe.Ingredients
            .Select(i => products.GetValueOrDefault(i.ProductId)?.Food)
            .ToList();
        var knownFoods = foods.OfType<FoodDetailsDto>().ToList();

        // Fehlt ein Produkt (oder ist kein Lebensmittel), wissen wir nicht, was drin ist.
        // Dann lieber "unbekannt" sagen als ein falsches "vegan, ohne Milch".
        var hasUnknown = knownFoods.Count < foods.Count;

        return new RecipeDto(
            recipe.Id,
            recipe.Name,
            recipe.Description,
            recipe.Servings,
            recipe.Creator,
            recipe.CreatedAt,
            recipe.ImageId,
            recipe.CookingTime,
            hasUnknown ? null : Diet(knownFoods),
            knownFoods.SelectMany(f => f.Allergens).Distinct().Order().ToList(),   // mindestens diese, bei hasUnknown evtl. mehr
            hasUnknown,
            recipe.Ingredients.Select(i => i.ToDto(products)).ToList(),
            recipe.CookingSteps.OrderBy(s => s.Order).Select(s => s.ToDto(ingredientsById, products)).ToList(),
            RecipeAutomation.FindIssues(recipe, products));
    }

    // Die "schwächste" Zutat bestimmt die Ernährungsform (DietType ist aufsteigend sortiert).
    // Ohne Zutaten gibt es keine Aussage.
    private static DietType? Diet(IReadOnlyList<FoodDetailsDto> foods) =>
        foods.Count == 0 ? null : foods.Min(f => f.Diet);

    private static IngredientDto ToDto(this Ingredient ingredient, IReadOnlyDictionary<Guid, ProductDto> products) => new(
        ingredient.Id,
        ingredient.ProductId,
        products.GetValueOrDefault(ingredient.ProductId)?.Name ?? UnknownProductName,
        products.GetValueOrDefault(ingredient.ProductId)?.ImageId,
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
            .ToList(),
        step.Kind,
        step.TargetTemperature);
}
