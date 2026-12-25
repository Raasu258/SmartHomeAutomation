using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class ProductMappings
{
    public static ProductDto ToDto(this Product product) => new(
        product.Id,
        product.Name,
        product.DefaultUnit,
        product.Origin,
        product.IsArchived,
        product.DeletionRequestedAt,
        product.CreatedAt,
        product is FoodProduct food
            ? new FoodDetailsDto(food.Category, food.Diet, food.Allergens, food.Dosing)
            : null,
        product.DefaultStorageLocationId,
        product.ImageId,
        product.CategoryId,
        product.CustomFieldValues.Select(v => v.ToDto()).ToList(),
        product.MinimumStock,
        product.IsAlwaysAvailable,
        product.Translations.ToDictionary(t => t.Language, t => t.Name));
}
