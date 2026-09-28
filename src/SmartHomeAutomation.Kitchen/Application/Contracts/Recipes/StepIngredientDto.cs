using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

public sealed record StepIngredientDto(Guid IngredientId, string ProductName, decimal Amount, MeasuringUnit Unit);
