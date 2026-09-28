using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Inventory.Application.Contracts.Products;

public sealed record FoodDetailsDto(FoodCategory Category, DietType Diet, IReadOnlyList<Allergen> Allergens);
