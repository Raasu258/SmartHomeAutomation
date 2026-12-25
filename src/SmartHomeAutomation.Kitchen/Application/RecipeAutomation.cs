using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// "Könnte eine voll ausgestattete Küche dieses Maschinenrezept ohne Hilfe kochen?" Antwort als Liste von Gründen, warum
// nicht. Leer = ja. Bewusst keine Regel in der Entity: Ein Schritt Handarbeit ist völlig in Ordnung.
internal static class RecipeAutomation
{
    // Erwartet ein Recipe mit Ingredients und MachineRecipe (inkl. Steps).
    public static IReadOnlyList<string> FindIssues(Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        // Ein veraltetes Maschinenrezept muss sowieso erst jemand prüfen, seine Mengen passen vielleicht gar nicht mehr.
        if (recipe.MachineRecipe is not { } machine || machine.IsOutdated(recipe))
            return [];

        var steps = machine.Steps.OrderBy(s => s.Order).Select(s => FindIssue(s, NameOf(s.ProductId)));
        var unused = machine.FindUnused(recipe)
            .Select(rest => T($"{rest.Amount:0.###} {rest.Unit.ToLabel()} {NameOf(rest.ProductId)}: kommt in keinem Schritt vor."));
        return steps.OfType<string>().Concat(unused).Distinct().ToList();

        string NameOf(Guid? productId) => RecipeMappings.NameOf(productId, products);
        string? FindIssue(MachineStep step, string product) => step.Kind switch
        {
            MachineStepKind.Manual => T($"Schritt {step.Order} ist Handarbeit: {recipe.Translate(step.Instruction) ?? product}"),
            MachineStepKind.Dose => products.GetValueOrDefault(step.ProductId!.Value)?.Food?.Dosing switch
            {
                null => T($"Bei '{product}' ist nicht angegeben, ob es dosierbar ist."),
                DosingKind.NotDosable => T($"'{product}' ist nicht dosierbar."),
                _ => null
            },
            _ => null
        };
    }
}
