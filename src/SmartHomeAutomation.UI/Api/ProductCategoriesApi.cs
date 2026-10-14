using SmartHomeAutomation.Inventory.Contracts.Categories;

namespace SmartHomeAutomation.UI.Api;

public sealed class ProductCategoriesApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/categories";

    public Task<IReadOnlyList<ProductCategoryDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductCategoryDto>>(Base, ct);

    public Task<ProductCategoryDto> CreateAsync(CreateProductCategoryRequest request, CancellationToken ct = default) =>
        PostAsync<ProductCategoryDto>(Base, request, ct);

    public Task<ProductCategoryDto> UpdateAsync(Guid id, UpdateProductCategoryRequest request, CancellationToken ct = default) =>
        PutAsync<ProductCategoryDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
