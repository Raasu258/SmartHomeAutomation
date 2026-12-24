
namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Dosing null = noch nicht angegeben.
public sealed record FoodDetailsDto(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen> Allergens, DosingKind? Dosing);
