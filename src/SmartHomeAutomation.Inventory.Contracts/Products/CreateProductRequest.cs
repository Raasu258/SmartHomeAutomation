
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Mit Food → Lebensmittel (FoodProduct), ohne Food → sonstiges Produkt.
// DefaultStorageLocationId ist optional (null = kein Standard-Lagerort).
public sealed record CreateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    FoodDetailsInput? Food,
    Guid? DefaultStorageLocationId = null);
