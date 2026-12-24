
namespace SmartHomeAutomation.Inventory.Contracts.Products;

public sealed record FoodDetailsInput(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen>? Allergens, DosingKind? Dosing = null);
