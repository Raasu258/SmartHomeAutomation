using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

public sealed record IngredientDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    decimal Amount,
    MeasuringUnit Unit,
    string? Note);
