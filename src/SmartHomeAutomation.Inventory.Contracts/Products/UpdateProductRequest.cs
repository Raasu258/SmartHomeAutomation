
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Die Art (Lebensmittel ja/nein) kann nachträglich nicht geändert werden:
// Food muss genau dann gesetzt sein, wenn das Produkt ein Lebensmittel ist.
// PUT ersetzt alles: DefaultStorageLocationId/CategoryId weglassen = Lagerort/Kategorie entfernen,
// CustomFieldValues weglassen = alle Zusatzfelder leeren.
// MinimumStock gilt in der neuen DefaultUnit aus diesem Request.
// Translations weglassen = alle übersetzten Namen entfernen.
public sealed record UpdateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    FoodDetailsInput? Food,
    Guid? DefaultStorageLocationId = null,
    Guid? CategoryId = null,
    IReadOnlyList<CustomFieldValueInput>? CustomFieldValues = null,
    decimal? MinimumStock = null,
    bool IsAlwaysAvailable = false,
    IReadOnlyDictionary<string, string>? Translations = null);
