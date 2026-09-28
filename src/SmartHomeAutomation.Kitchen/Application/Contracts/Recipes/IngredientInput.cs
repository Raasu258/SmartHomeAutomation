using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

// ProductId muss ein Lebensmittel (Product mit Food-Details) aus dem Inventory-Katalog sein.
public sealed record IngredientInput(Guid ProductId, decimal Amount, MeasuringUnit Unit, string? Note);
