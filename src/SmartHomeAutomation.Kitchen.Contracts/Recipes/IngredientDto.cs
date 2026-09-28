using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

public sealed record IngredientDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    decimal Amount,
    MeasuringUnit Unit,
    string? Note);
