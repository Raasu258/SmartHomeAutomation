using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Gehört zum Aggregate Recipe: wird nur über Recipe.AddStep erzeugt.
internal sealed class CookingStep
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 1000;

    // Grenzen in °C. Fangen Tippfehler ab (1000 statt 100), bevor daraus einmal ein Heizbefehl wird.
    public const int MinTemperature = 30;
    public const int MaxTemperature = 250;

    private readonly List<StepIngredient> _usedIngredients = [];

    public Guid Id { get; private set; }
    public Guid RecipeId { get; private set; }
    public int Order { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public TimeSpan Duration { get; private set; }
    public CookingStepKind Kind { get; private set; }

    // Nur bei Heat. Darf auch dort fehlen, dann ist das Rezept nur nicht automatisierbar (siehe RecipeAutomation).
    public int? TargetTemperature { get; private set; }
    public IReadOnlyList<StepIngredient> UsedIngredients => _usedIngredients;

    private CookingStep() { }  // für EF Core

    internal CookingStep(int order, string name, string? description, TimeSpan duration, CookingStepKind kind, int? targetTemperature)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(order);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));

        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(description.Length, MaxDescriptionLength, nameof(description));

        EnumGuard.ThrowIfUndefined(kind);
        if (targetTemperature is { } temperature)
        {
            if (kind != CookingStepKind.Heat)
                throw new ArgumentException($"Schritt '{name}': Eine Temperatur gibt es nur beim Erhitzen.", nameof(targetTemperature));
            ArgumentOutOfRangeException.ThrowIfLessThan(temperature, MinTemperature, nameof(targetTemperature));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(temperature, MaxTemperature, nameof(targetTemperature));
        }

        Id = Guid.CreateVersion7();
        Order = order;
        Name = name;
        Description = description;
        Duration = duration;
        Kind = kind;
        TargetTemperature = targetTemperature;
    }

    // Prüfungen, die das ganze Rezept betreffen (gehört die Zutat dazu? Menge reicht?), macht Recipe.
    internal void UseIngredient(Guid ingredientId, decimal amount)
    {
        if (_usedIngredients.Any(u => u.IngredientId == ingredientId))
            throw new ArgumentException($"Zutat {ingredientId} ist in Schritt {Order} bereits zugeordnet.");

        _usedIngredients.Add(new StepIngredient(ingredientId, amount));
    }

    internal void RemoveIngredient(Guid ingredientId) =>
        _usedIngredients.RemoveAll(u => u.IngredientId == ingredientId);
}
