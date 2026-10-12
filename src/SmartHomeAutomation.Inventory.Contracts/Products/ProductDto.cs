
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Food ist nur bei Lebensmitteln gesetzt. Flach statt polymorph, damit JSON und Clients einfach bleiben.
public sealed record ProductDto(
    Guid Id,
    string Name,
    MeasuringUnit DefaultUnit,
    bool IsArchived,
    DateTime CreatedAt,
    FoodDetailsDto? Food,
    Guid? DefaultStorageLocationId);
