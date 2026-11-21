using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;
using SmartHomeAutomation.Inventory.Domain;

namespace SmartHomeAutomation.Inventory.Application.Services;

// Open Food Facts: kostenlos, kein API-Key, passt nur zu weltweiten GTINs (siehe vision/data-strategy.md).
// Laden-interne Codes (BarcodeKind.StoreCode) gibt es dort naturgemäß nicht.
internal sealed class OpenFoodFactsLookupService(HttpClient http) : IExternalProductLookupService
{
    public async Task<ExternalProductSuggestionDto?> LookupAsync(string code, CancellationToken ct = default)
    {
        code = Gtin.Normalize(code);
        if (!Gtin.IsValid(code) || Gtin.IsRestricted(code))
            return null;

        OffResponse? body;
        try
        {
            body = await http.GetFromJsonAsync<OffResponse>(
                $"api/v2/product/{code}.json?fields=product_name,brands,image_url", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Nicht erreichbar, zu langsam, oder eine unerwartete Antwortform: kein Vorschlag statt Fehler.
            return null;
        }

        if (body is not { Status: 1, Product.ProductName: { Length: > 0 } name })
            return null;

        return new ExternalProductSuggestionDto(code, name, body.Product.Brands, body.Product.ImageUrl);
    }

    private sealed record OffResponse(int Status, OffProduct? Product);

    private sealed record OffProduct(
        [property: JsonPropertyName("product_name")] string? ProductName,
        string? Brands,
        [property: JsonPropertyName("image_url")] string? ImageUrl);
}
