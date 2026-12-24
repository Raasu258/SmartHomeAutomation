using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Gehört zum Aggregate Recipe: wird nur über Recipe.AddIngredient erzeugt.
internal sealed class Ingredient
{
    public const int MaxNoteLength = 200;

    public Guid Id { get; private set; }
    public Guid RecipeId { get; private set; }

    // Verweis auf ein FoodProduct im Inventory-Modul. Bewusst ohne Navigation und ohne Foreign Key:
    // Die Tabelle liegt in einem anderen Schema und gehört einem anderen Modul.
    public Guid ProductId { get; private set; }

    public decimal Amount { get; private set; }
    
    public MeasuringUnit Unit { get; private set; }
    public string? Note { get; private set; }

    private Ingredient() { }  // für EF Core

    internal Ingredient(Guid productId, decimal amount, MeasuringUnit unit, string? note)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException(T("ProductId darf nicht leer sein."), nameof(productId));
        Quantity.ThrowIfInvalid(amount);
        EnumGuard.ThrowIfUndefined(unit);

        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(note.Length, MaxNoteLength, nameof(note));

        Id = Guid.CreateVersion7();
        ProductId = productId;
        Amount = amount;
        Unit = unit;
        Note = note;
    }
}
