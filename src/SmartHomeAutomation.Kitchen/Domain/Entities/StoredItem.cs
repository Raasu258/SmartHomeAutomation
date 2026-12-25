namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Ein Produkt in einem Schrank der 3D-Küche. Gehört zur Station, geändert wird es nur über sie.
internal sealed class StoredItem
{
    public Guid StationId { get; private set; }
    public Guid ProductId { get; private set; }   // ohne FK, das Produkt liegt im Inventory-Modul
    public decimal Amount { get; internal set; }  // in der Einheit des Produkts

    public bool IsFrozen { get; internal set; }   // liegt im Gefrierfach
    public int Slot { get; internal set; }        // Nummer des Fachs, ab 1. Kombi: jedes Abteil zählt für sich

    // Der Behälter ist gerade beim Topf (siehe Station.MarkContainer). Bleibt er nach einem Not-Aus irgendwo stehen, bittet die
    // Küche beim nächsten Mal jemanden, ihn zurückzustellen.
    public bool IsOut { get; internal set; }

    private StoredItem() { }  // für EF Core

    internal StoredItem(Guid stationId, Guid productId) => (StationId, ProductId) = (stationId, productId);
}
