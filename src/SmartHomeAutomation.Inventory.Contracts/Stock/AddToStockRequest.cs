namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Einlagern: legt immer eine neue Charge an. Unit darf jede Einheit sein, die sich in die DefaultUnit des
// Produkts umrechnen lässt (500 g bei einem Produkt in kg → 0,5 kg). Prise geht nicht, die ist nur geschätzt.
public sealed record AddToStockRequest(
    Guid ProductId,
    Guid StorageLocationId,
    decimal Amount,
    MeasuringUnit Unit,
    DateOnly? BestBefore = null);
