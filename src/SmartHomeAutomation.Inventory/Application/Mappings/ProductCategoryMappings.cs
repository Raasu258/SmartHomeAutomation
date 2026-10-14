using SmartHomeAutomation.Inventory.Contracts.Categories;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class ProductCategoryMappings
{
    public static ProductCategoryDto ToDto(this ProductCategory category) =>
        new(category.Id, category.Name);
}
