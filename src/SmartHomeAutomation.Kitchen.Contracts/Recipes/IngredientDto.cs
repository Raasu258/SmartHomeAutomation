using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// ProductImageId: Bild des Produkts, liegt im Inventory (GET /api/inventory/images/{id}).
public sealed record IngredientDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    Guid? ProductImageId,
    decimal Amount,
    MeasuringUnit Unit,
    string? Note);
