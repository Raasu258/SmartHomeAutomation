using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.UI.Api;

public sealed class ProductsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/products";

    public Task<IReadOnlyList<ProductDto>> GetAllAsync(
        bool foodOnly = false, bool includeArchived = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductDto>>($"{Base}?foodOnly={foodOnly}&includeArchived={includeArchived}", ct);

    public Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<ProductDto>($"{Base}/{id}", ct);

    public Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct = default) =>
        PostAsync<ProductDto>(Base, request, ct);

    public Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default) =>
        PutAsync<ProductDto>($"{Base}/{id}", request, ct);

    public Task ArchiveAsync(Guid id, CancellationToken ct = default) => PostAsync($"{Base}/{id}/archive", ct);
    public Task RestoreAsync(Guid id, CancellationToken ct = default) => PostAsync($"{Base}/{id}/restore", ct);
}
