using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

public sealed record StepIngredientDto(Guid IngredientId, string ProductName, decimal Amount, MeasuringUnit Unit);
