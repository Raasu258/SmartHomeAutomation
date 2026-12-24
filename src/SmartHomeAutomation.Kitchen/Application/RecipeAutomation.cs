using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// "Könnte eine Maschine dieses Rezept ohne Hilfe kochen?" Antwort als Liste von Gründen, warum nicht. Leer = ja.
// Bewusst keine Regel in der Entity: Ein Rezept mit Handarbeit ist völlig in Ordnung, nur eben nicht automatisch.
internal static class RecipeAutomation
{
    // Erwartet ein Recipe mit Ingredients und CookingSteps (inkl. UsedIngredients).
    public static IReadOnlyList<string> FindIssues(Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        if (recipe.CookingSteps.Count == 0)
            return ["Das Rezept hat keine Schritte."];

        var steps = recipe.CookingSteps.OrderBy(s => s.Order).Select(FindIssue);
        var ingredients = recipe.Ingredients.Select(i => FindIssue(i, recipe, products.GetValueOrDefault(i.ProductId)));
        return steps.Concat(ingredients).OfType<string>().Distinct().ToList();
    }

    private static string? FindIssue(CookingStep step)
    {
        var problem = step.Kind switch
        {
            CookingStepKind.Manual => "ist Handarbeit",
            CookingStepKind.Dose when step.UsedIngredients.Count == 0 => "dosiert keine Zutat",
            CookingStepKind.Heat when step.TargetTemperature is null => "hat keine Zieltemperatur",
            CookingStepKind.Wait when step.Duration == TimeSpan.Zero => "hat keine Dauer",
            _ => null
        };
        return problem is null ? null : $"Schritt {step.Order} '{step.Name}' {problem}.";
    }

    private static string? FindIssue(Ingredient ingredient, Recipe recipe, ProductDto? product)
    {
        var name = product?.Name ?? RecipeMappings.UnknownProductName;

        if (ingredient.Unit.IsEstimate())
            return $"'{name}' ist nur geschätzt, eine Maschine braucht eine genaue Menge.";
        if (product?.Food?.Dosing is not { } dosing)
            return $"Bei '{name}' ist nicht angegeben, ob es dosierbar ist.";
        if (dosing == DosingKind.NotDosable)
            return $"'{name}' ist nicht dosierbar.";

        // Zutaten kommen nur über Dosier-Schritte in den Topf. Alles andere müsste jemand von Hand zugeben.
        var dosed = recipe.CookingSteps
            .Where(s => s.Kind == CookingStepKind.Dose)
            .SelectMany(s => s.UsedIngredients)
            .Where(u => u.IngredientId == ingredient.Id)
            .Sum(u => u.Amount);
        return dosed < ingredient.Amount
            ? $"'{name}': Nur {dosed:0.###} von {ingredient.Amount:0.###} werden in Dosier-Schritten zugegeben."
            : null;
    }
}
