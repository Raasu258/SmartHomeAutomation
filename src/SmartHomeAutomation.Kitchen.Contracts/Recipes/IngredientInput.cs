using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// ProductId muss ein Lebensmittel (Product mit Food-Details) aus dem Inventory-Katalog sein.
public sealed record IngredientInput(Guid ProductId, decimal Amount, MeasuringUnit Unit, string? Note);
