
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// ImageId: Bild abrufen über GET /api/inventory/images/{imageId}. Null = kein Bild.
// Food ist nur bei Lebensmitteln gesetzt. Flach statt polymorph, damit JSON und Clients einfach bleiben.
public sealed record ProductDto(
    Guid Id,
    string Name,
    MeasuringUnit DefaultUnit,
    ProductOrigin Origin,
    bool IsArchived,
    DateTime CreatedAt,
    FoodDetailsDto? Food,
    Guid? DefaultStorageLocationId,
    Guid? ImageId,
    Guid? CategoryId,
    IReadOnlyList<CustomFieldValueDto> CustomFieldValues);
