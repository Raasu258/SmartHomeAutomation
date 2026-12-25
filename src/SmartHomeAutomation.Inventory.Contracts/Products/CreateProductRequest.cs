
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Mit Food → Lebensmittel (FoodProduct), ohne Food → sonstiges Produkt.
// DefaultStorageLocationId und CategoryId sind optional (null = keiner bzw. keine).
// MinimumStock: siehe ProductDto. Einheit ist DefaultUnit.
// Translations: Name pro Sprache, z. B. "en" → "Milk". Optional, ohne gilt überall Name.
public sealed record CreateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    FoodDetailsInput? Food,
    Guid? DefaultStorageLocationId = null,
    Guid? CategoryId = null,
    IReadOnlyList<CustomFieldValueInput>? CustomFieldValues = null,
    decimal? MinimumStock = null,
    bool IsAlwaysAvailable = false,
    IReadOnlyDictionary<string, string>? Translations = null);
