using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.UI.Api;

public sealed class BarcodesApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/barcodes";

    // Leere Liste = Code unbekannt, kein Fehler. Ohne storeId: GTIN-Treffer + Codes aller Läden.
    public Task<IReadOnlyList<BarcodeMatchDto>> LookupAsync(string code, Guid? storeId = null, CancellationToken ct = default)
    {
        var url = $"{Base}/lookup/{Uri.EscapeDataString(code)}";
        if (storeId is { } id)
            url += $"?storeId={id}";
        return GetAsync<IReadOnlyList<BarcodeMatchDto>>(url, ct);
    }

    // Null = kein Vorschlag (kein GTIN, nicht bei Open Food Facts bekannt, oder nicht erreichbar).
    public Task<ExternalProductSuggestionDto?> LookupExternalAsync(string code, CancellationToken ct = default) =>
        FindAsync<ExternalProductSuggestionDto>($"{Base}/external/{Uri.EscapeDataString(code)}", ct);

    public Task<ProductBarcodeDto> AddAsync(Guid productId, CreateProductBarcodeRequest request, CancellationToken ct = default) =>
        PostAsync<ProductBarcodeDto>($"api/inventory/products/{productId}/barcodes", request, ct);

    public Task<ProductBarcodeDto> UpdateAsync(Guid id, UpdateProductBarcodeRequest request, CancellationToken ct = default) =>
        PutAsync<ProductBarcodeDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
