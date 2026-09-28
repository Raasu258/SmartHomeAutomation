
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Mit Food → Lebensmittel (FoodProduct), ohne Food → sonstiges Produkt.
public sealed record CreateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    string? Barcode,
    FoodDetailsInput? Food);
