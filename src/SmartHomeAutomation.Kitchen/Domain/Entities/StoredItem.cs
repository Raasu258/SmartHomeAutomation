namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Ein Produkt in einem Schrank der 3D-Küche. Gehört zur Station, geändert wird es nur über sie.
internal sealed class StoredItem
{
    public Guid StationId { get; private set; }
    public Guid ProductId { get; private set; }   // ohne FK, das Produkt liegt im Inventory-Modul
    public decimal Amount { get; internal set; }  // in der Einheit des Produkts

    private StoredItem() { }  // für EF Core

    internal StoredItem(Guid stationId, Guid productId, decimal amount) =>
        (StationId, ProductId, Amount) = (stationId, productId, amount);
}
