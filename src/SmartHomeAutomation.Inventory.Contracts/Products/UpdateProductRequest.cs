
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Die Art (Lebensmittel ja/nein) kann nachträglich nicht geändert werden:
// Food muss genau dann gesetzt sein, wenn das Produkt ein Lebensmittel ist.
// PUT ersetzt alles: DefaultStorageLocationId weglassen = Lagerort entfernen.
public sealed record UpdateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    FoodDetailsInput? Food,
    Guid? DefaultStorageLocationId = null);
