using SmartHomeAutomation.Inventory.Contracts.Categories;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductCategoryService
{
    Task<IReadOnlyList<ProductCategoryDto>> GetAllAsync(CancellationToken ct = default);
    Task<ProductCategoryDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductCategoryDto> CreateAsync(CreateProductCategoryRequest request, CancellationToken ct = default);
    Task<ProductCategoryDto?> UpdateAsync(Guid id, UpdateProductCategoryRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
