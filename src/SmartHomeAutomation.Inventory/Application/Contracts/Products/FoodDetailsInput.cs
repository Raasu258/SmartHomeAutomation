using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Inventory.Application.Contracts.Products;

public sealed record FoodDetailsInput(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen>? Allergens);
