using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Welche Zutat des Rezepts wird in welchem Schritt in welcher Menge verwendet.
// Die Einheit ist immer die der Zutat. Schlüssel: (CookingStepId, IngredientId).
internal sealed class StepIngredient
{
    public Guid CookingStepId { get; private set; }
    public Guid IngredientId { get; private set; }
    public decimal Amount { get; private set; }

    private StepIngredient() { }  // für EF Core

    internal StepIngredient(Guid ingredientId, decimal amount)
    {
        Quantity.ThrowIfInvalid(amount);
        IngredientId = ingredientId;
        Amount = amount;
    }
}
