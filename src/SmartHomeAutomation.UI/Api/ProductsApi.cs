using System.Net;
using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.UI.Api;

public sealed class ProductsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/products";

    public Task<IReadOnlyList<ProductDto>> GetAllAsync(
        bool foodOnly = false, bool includeArchived = false, Guid? categoryId = null, CancellationToken ct = default)
    {
        var url = $"{Base}?foodOnly={foodOnly}&includeArchived={includeArchived}";
        if (categoryId is { } id)
            url += $"&categoryId={id}";
        return GetAsync<IReadOnlyList<ProductDto>>(url, ct);
    }

    public Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<ProductDto>($"{Base}/{id}", ct);

    public Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct = default) =>
        PostAsync<ProductDto>(Base, request, ct);

    public Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default) =>
        PutAsync<ProductDto>($"{Base}/{id}", request, ct);

    public Task ArchiveAsync(Guid id, CancellationToken ct = default) => PostAsync($"{Base}/{id}/archive", ct);
    public Task RestoreAsync(Guid id, CancellationToken ct = default) => PostAsync($"{Base}/{id}/restore", ct);

    // true = sofort gelöscht (204). false = noch Bestand oder in Rezepten, deshalb nur vorgemerkt (202).
    // Grundbestand (Origin Seed) → ApiException (409).
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        await DeleteWithStatusAsync($"{Base}/{id}", ct) == HttpStatusCode.NoContent;

    // Nach dem Speichern aufrufen. Ohne Änderung kein Request.
    public async Task<ProductDto> ApplyImageAsync(ProductDto product, ImageChange? change, CancellationToken ct = default) => change switch
    {
        null => product,
        { IsRemove: true } => await DeleteAsync<ProductDto>($"{Base}/{product.Id}/image", ct),
        _ => await PutFileAsync<ProductDto>($"{Base}/{product.Id}/image", change.Data, change.ContentType, "image", ct),
    };
}
