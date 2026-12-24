using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Wie eine Maschine ein Rezept kocht: jeder Schritt genau eine Handlung mit Menge, Temperatur, Zeit und Leistung.
//
// Getrennt vom Recipe, weil beide aus verschiedenen Quellen kommen und verschieden oft geändert werden: Das Rezept schreibt
// ein Mensch oder kommt aus dem Internet, das Maschinenrezept stellt man auf die eigene Küche ein. Verbunden sind sie über
//   RecipeId         zu welchem Rezept es gehört (1:1),
//   RecipeRevision   für welchen Stand des Rezepts es geprüft wurde,
//   MachineStep.RecipeStep   welcher Rezeptschritt damit umgesetzt wird.
//
// Gehört zum Aggregate Recipe: wird nur über Recipe.ChangeMachineRecipe geändert.
internal sealed class MachineRecipe
{
    private readonly List<MachineStep> _steps = [];

    public Guid Id { get; private set; }
    public Guid RecipeId { get; private set; }
    public int RecipeRevision { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyList<MachineStep> Steps => _steps;

    // Wurde das Rezept geändert, seit jemand das Maschinenrezept geprüft hat?
    public bool IsOutdated(Recipe recipe) => RecipeRevision != recipe.Revision;

    private MachineRecipe() { }  // für EF Core

    internal MachineRecipe(Recipe recipe, IReadOnlyList<MachineStepInput> steps)
    {
        Id = Guid.CreateVersion7();
        RecipeId = recipe.Id;
        ReplaceSteps(recipe, steps);
    }

    internal void ReplaceSteps(Recipe recipe, IReadOnlyList<MachineStepInput> inputs)
    {
        if (inputs.Count == 0)
            throw new ArgumentException(T("Das Maschinenrezept hat keine Schritte."));

        // Erst alles prüfen, dann ersetzen. Bei einem Fehler bleibt der alte Stand vollständig erhalten.
        var steps = inputs.Select((input, i) => new MachineStep(i + 1, input)).ToList();
        foreach (var step in steps.Where(s => s.RecipeStep > recipe.CookingSteps.Count))
            throw new ArgumentException(T($"Maschinenschritt {step.Order}: Einen Rezeptschritt {step.RecipeStep} gibt es nicht."));
        foreach (var productId in steps.Select(s => s.ProductId).OfType<Guid>().Distinct())
            EnsureRecipeHasEnough(recipe, productId, steps);

        _steps.Clear();
        _steps.AddRange(steps);
        RecipeRevision = recipe.Revision;
        UpdatedAt = DateTime.UtcNow;
    }

    // Was das Rezept verlangt, hier aber in keinem Schritt (ganz) vorkommt. Mengen für die Portionen des Rezepts.
    // Nur sinnvoll, wenn es nicht veraltet ist.
    public IReadOnlyList<ProductAmount> FindUnused(Recipe recipe) =>
        recipe.Ingredients
            .GroupBy(i => i.ProductId)
            .Select(ingredients => _steps.All(s => s.ProductId != ingredients.Key)
                ? ingredients.Select(i => new ProductAmount(i.ProductId, i.Amount, i.Unit)).ToList()
                : CalculateRest(ingredients.ToList(), _steps) is { Amount: > 0 } rest ? [rest] : [])
            .SelectMany(rest => rest)
            .ToList();

    // Der Bestand wird nach dem Rezept reserviert und abgebucht. Mehr darf die Maschine deshalb nicht verbrauchen.
    private static void EnsureRecipeHasEnough(Recipe recipe, Guid productId, IReadOnlyList<MachineStep> steps)
    {
        var ingredients = recipe.Ingredients.Where(i => i.ProductId == productId).ToList();
        if (ingredients.Count == 0)
            throw new ArgumentException(T($"Produkt {productId} ist keine Zutat dieses Rezepts."));
        if (CalculateRest(ingredients, steps) is { Amount: < 0 } rest)
            throw new ArgumentException(
                T($"Produkt {productId}: Das Maschinenrezept verwendet {-rest.Amount:0.###} {rest.Unit.ToLabel()} mehr als das Rezept."));
    }

    // null = lässt sich nicht vergleichen, weil im Rezept eine Prise steht. Genau dafür ist das Maschinenrezept da:
    // "eine Prise" im Rezept, 0,5 g für die Maschine.
    private static ProductAmount? CalculateRest(IReadOnlyList<Ingredient> ingredients, IReadOnlyList<MachineStep> steps)
    {
        if (ingredients.Any(i => i.Unit.IsEstimate()))
            return null;

        var (productId, unit) = (ingredients[0].ProductId, ingredients[0].Unit);
        var available = ingredients.Sum(i => ConvertTo(unit, i.Amount, i.Unit));
        var used = steps.Where(s => s.ProductId == productId).Sum(s => ConvertTo(unit, s.Amount!.Value, s.Unit!.Value));
        return new ProductAmount(productId, available - used, unit);
    }

    private static decimal ConvertTo(MeasuringUnit unit, decimal amount, MeasuringUnit from) =>
        MeasuringUnitConversion.TryConvert(amount, from, unit, out var converted)
            ? converted
            : throw new ArgumentException(T($"{from.ToLabel()} lässt sich nicht in {unit.ToLabel()} (Einheit im Rezept) umrechnen."));
}
