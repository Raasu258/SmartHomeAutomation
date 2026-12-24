using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Eine Zeile Verlauf: "Am 24.12. wurden 200 g Mehl verbraucht." Der Bestand selbst steht in StockEntry, hier steht,
// wie er zustande kam. Daraus lässt sich später berechnen, wie viel man pro Woche braucht oder wegwirft. Nachträglich
// geht das nicht, deshalb wird von Anfang an mitgeschrieben.
//
// Wird nur angelegt, nie geändert. Jede Stelle, die Bestand ändert, muss selbst eine Zeile schreiben:
// StockService, StockReservationService und ReceiptService.
internal sealed class StockMovement
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public StockMovementKind Kind { get; private set; }

    // Mit Vorzeichen: Alle Zeilen eines Produkts zusammengezählt ergeben seinen Bestand.
    public decimal Amount { get; private set; }

    // Eigene Kopie der Einheit. Stellt man das Produkt später von g auf kg um, stimmen die alten Zeilen weiterhin.
    public MeasuringUnit Unit { get; private set; }
    public DateTime OccurredAt { get; private set; }

    // Der Job, der den Bestand geändert hat. Ohne FK, wie bei StockReservation.OwnerId.
    public Guid? OwnerId { get; private set; }

    private StockMovement() { }  // für EF Core

    private StockMovement(Product product, StockMovementKind kind, decimal amount, Guid? ownerId)
    {
        EnumGuard.ThrowIfUndefined(kind);
        Quantity.ThrowIfInvalid(Math.Abs(amount), nameof(amount));

        Id = Guid.CreateVersion7();
        ProductId = product.Id;
        Kind = kind;
        Amount = amount;
        Unit = product.DefaultUnit;
        OccurredAt = DateTime.UtcNow;
        OwnerId = ownerId;
    }

    // Eigene Methoden statt eines öffentlichen Konstruktors: So kann niemand das Vorzeichen vergessen.
    public static StockMovement Added(Product product, decimal amount) =>
        new(product, StockMovementKind.Added, amount, ownerId: null);

    public static StockMovement Consumed(Product product, decimal amount, Guid? ownerId = null) =>
        new(product, StockMovementKind.Consumed, -amount, ownerId);

    public static StockMovement Discarded(Product product, decimal amount, Guid? ownerId = null) =>
        new(product, StockMovementKind.Discarded, -amount, ownerId);

    public static StockMovement Corrected(Product product, decimal difference) =>
        new(product, StockMovementKind.Corrected, difference, ownerId: null);
}
