using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Inventory.Application.Contracts.Products;

// Die Art (Lebensmittel ja/nein) kann nachträglich nicht geändert werden:
// Food muss genau dann gesetzt sein, wenn das Produkt ein Lebensmittel ist.
public sealed record UpdateProductRequest(
    string Name,
    MeasuringUnit DefaultUnit,
    string? Barcode,
    FoodDetailsInput? Food);
