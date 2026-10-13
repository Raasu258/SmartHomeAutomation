
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Die Art (Lebensmittel ja/nein) kann nachträglich nicht geändert werden:
// Food muss genau dann gesetzt sein, wenn das Produkt ein Lebensmittel ist.
// PUT ersetzt alles: DefaultStorageLocationId/CategoryId weglassen = Lagerort/Kategorie entfernen,
// CustomFieldValues weglassen = alle Zusatzfelder leeren.
public sealed record UpdateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    FoodDetailsInput? Food,
    Guid? DefaultStorageLocationId = null,
    Guid? CategoryId = null,
    IReadOnlyList<CustomFieldValueInput>? CustomFieldValues = null);
