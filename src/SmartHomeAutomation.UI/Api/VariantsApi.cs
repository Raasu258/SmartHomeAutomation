using SmartHomeAutomation.Inventory.Contracts.Variants;

namespace SmartHomeAutomation.UI.Api;

public sealed class VariantsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/variants";

    // Ohne productId alle Varianten.
    public Task<IReadOnlyList<ProductVariantDto>> GetAllAsync(Guid? productId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductVariantDto>>(productId is { } id ? $"api/inventory/products/{id}/variants" : Base, ct);

    public Task<ProductVariantDto> CreateAsync(Guid productId, CreateProductVariantRequest request, CancellationToken ct = default) =>
        PostAsync<ProductVariantDto>($"api/inventory/products/{productId}/variants", request, ct);

    public Task<ProductVariantDto> UpdateAsync(Guid id, UpdateProductVariantRequest request, CancellationToken ct = default) =>
        PutAsync<ProductVariantDto>($"{Base}/{id}", request, ct);

    public Task<ProductVariantDto> MoveAsync(Guid id, MoveProductVariantRequest request, CancellationToken ct = default) =>
        PostAsync<ProductVariantDto>($"{Base}/{id}/move", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
