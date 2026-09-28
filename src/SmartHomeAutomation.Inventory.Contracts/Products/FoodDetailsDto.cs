
namespace SmartHomeAutomation.Inventory.Contracts.Products;

public sealed record FoodDetailsDto(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen> Allergens);
