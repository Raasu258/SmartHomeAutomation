using System.Diagnostics.CodeAnalysis;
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
    // original: Texte so, wie sie eingegeben wurden, statt in der Sprache des Nutzers. Nötig zum Bearbeiten.
    public static RecipeDto ToDto(this Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products, bool original = false)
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
            Text(recipe.Name),
            Text(recipe.Description),
            recipe.Servings,
            recipe.Creator,
            recipe.CreatedAt,
            recipe.ImageId,
            recipe.CookingTime,
            hasUnknown ? null : Diet(knownFoods),
            knownFoods.SelectMany(f => f.Allergens).Distinct().Order().ToList(),   // mindestens diese, bei hasUnknown evtl. mehr
            hasUnknown,
            recipe.Ingredients.Select(i => i.ToDto(products, Text(i.Note))).ToList(),
            recipe.CookingSteps.OrderBy(s => s.Order).Select(s => s.ToDto(Text(s.Name), Text(s.Description), ingredientsById, products)).ToList(),
            recipe.Revision,
            recipe.MachineRecipe?.ToDto(recipe, products, Text));

        [return: NotNullIfNotNull(nameof(text))]
        string? Text(string? text) => original ? text : recipe.Translate(text);
    }

    public static string NameOf(Guid? productId, IReadOnlyDictionary<Guid, ProductDto> products) =>
        productId is { } id && products.TryGetValue(id, out var product) ? product.Name : UnknownProductName;

    private static MachineRecipeDto ToDto(
        this MachineRecipe machine, Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products, Func<string?, string?> text) => new(
        machine.Steps
            .OrderBy(s => s.Order)
            .Select(s => new MachineStepDto(
                s.Order, s.Kind, s.RecipeStep, text(s.Instruction),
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

    private static IngredientDto ToDto(this Ingredient ingredient, IReadOnlyDictionary<Guid, ProductDto> products, string? note) => new(
        ingredient.Id,
        ingredient.ProductId,
        NameOf(ingredient.ProductId, products),
        products.GetValueOrDefault(ingredient.ProductId)?.ImageId,
        ingredient.Amount,
        ingredient.Unit,
        note);

    private static CookingStepDto ToDto(
        this CookingStep step,
        string name,
        string? description,
        IReadOnlyDictionary<Guid, Ingredient> ingredientsById,
        IReadOnlyDictionary<Guid, ProductDto> products) => new(
        step.Id,
        step.Order,
        name,
        description,
        step.Duration,
        step.UsedIngredients
            .Select(u =>
            {
                var ingredient = ingredientsById[u.IngredientId];
                return new StepIngredientDto(u.IngredientId, NameOf(ingredient.ProductId, products), u.Amount, ingredient.Unit);
            })
            .ToList());
}
