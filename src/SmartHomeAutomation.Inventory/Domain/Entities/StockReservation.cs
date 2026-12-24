using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// "300 g Mehl gehören gerade Job X." Reserviert ist nur eine Menge, keine bestimmte Charge: Welche Charge es trifft,
// entscheidet sich erst beim Verbrauchen (zuerst ablaufende zuerst). Die Ware liegt noch im Regal und zählt zum Bestand.
//
// Regel über alle Reservierungen: Von keinem Produkt ist mehr reserviert, als da ist. Das prüfen StockService und
// StockReservationService, denn dafür braucht man alle Chargen.
internal sealed class StockReservation
{
    public Guid Id { get; private set; }

    // Wer reserviert hat, heute immer ein Job. Ohne FK: Der Job liegt in einem anderen Modul,
    // und Inventory soll Kitchen nicht kennen.
    public Guid OwnerId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal Amount { get; private set; }   // in der DefaultUnit des Produkts, wie beim Bestand

    private StockReservation() { }  // für EF Core

    public StockReservation(Guid ownerId, Guid productId, decimal amount)
    {
        if (ownerId == Guid.Empty)
            throw new ArgumentException(T("OwnerId darf nicht leer sein."), nameof(ownerId));
        if (productId == Guid.Empty)
            throw new ArgumentException(T("ProductId darf nicht leer sein."), nameof(productId));
        Quantity.ThrowIfInvalid(amount);

        Id = Guid.CreateVersion7();
        OwnerId = ownerId;
        ProductId = productId;
        Amount = amount;
    }
}
