using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Mappings;

internal static class RecipeMappings
{
    // Wird ein Produkt nicht mehr im Katalog gefunden, zeigen wir das statt abzustürzen.
    public static string UnknownProductName => T("(unbekanntes Produkt)");

    // Erwartet ein mit RecipeQueries.WithDetails geladenes Recipe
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
            recipe.Revision,
            recipe.MachineRecipe?.ToDto(recipe, products));
    }

    public static string NameOf(Guid? productId, IReadOnlyDictionary<Guid, ProductDto> products) =>
        productId is { } id && products.TryGetValue(id, out var product) ? product.Name : UnknownProductName;

    private static MachineRecipeDto ToDto(this MachineRecipe machine, Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products) => new(
        machine.Steps
            .OrderBy(s => s.Order)
            .Select(s => new MachineStepDto(
                s.Order, s.Kind, s.RecipeStep, s.Instruction,
                s.ProductId, s.ProductId is null ? null : NameOf(s.ProductId, products), s.Amount, s.Unit,
                s.TargetTemperature, s.Seconds, s.Power))
            .ToList(),
        machine.IsOutdated(recipe),
        machine.UpdatedAt,
        RecipeAutomation.FindIssues(recipe, products));

    // Die "schwächste" Zutat bestimmt die Ernährungsform (DietType ist aufsteigend sortiert).
    // Ohne Zutaten gibt es keine Aussage.
    private static DietType? Diet(IReadOnlyList<FoodDetailsDto> foods) =>
        foods.Count == 0 ? null : foods.Min(f => f.Diet);

    private static IngredientDto ToDto(this Ingredient ingredient, IReadOnlyDictionary<Guid, ProductDto> products) => new(
        ingredient.Id,
        ingredient.ProductId,
        NameOf(ingredient.ProductId, products),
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
                var name = NameOf(ingredient.ProductId, products);
                return new StepIngredientDto(u.IngredientId, name, u.Amount, ingredient.Unit);
            })
            .ToList());
}
