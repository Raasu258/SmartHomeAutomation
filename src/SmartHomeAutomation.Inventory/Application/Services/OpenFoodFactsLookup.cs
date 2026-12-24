using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Services;

// Open Food Facts: kostenlos, kein API-Key, Lizenz ODbL (Namensnennung nötig, steht im Scan-Dialog).
internal sealed class OpenFoodFactsLookup(HttpClient http, ILogger<OpenFoodFactsLookup> logger) : IProductLookup
{
    private const string Fields = "product_name,product_name_de,generic_name_de,brands,product_quantity,product_quantity_unit";

    // Die Menge kommt je nach Artikel als Zahl oder als Text ("500").
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public async Task<(ExternalLookupStatus Status, ProductSuggestionDto? Suggestion)> FindAsync(string gtin, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"api/v2/product/{gtin}.json?fields={Fields}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return (ExternalLookupStatus.NotFound, null);
            response.EnsureSuccessStatusCode();

            var product = (await response.Content.ReadFromJsonAsync<Response>(Json, ct))?.Product;
            return ToSuggestion(product) is { } suggestion
                ? (ExternalLookupStatus.Found, suggestion)
                : (ExternalLookupStatus.NotFound, null);
        }
        // Timeout und "Nutzer hat abgebrochen" werfen beide OperationCanceledException. Nur der Timeout gehört hierher.
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Open Food Facts hat für {Gtin} nicht brauchbar geantwortet.", gtin);
            return (ExternalLookupStatus.Unavailable, null);
        }
    }

    // Deutscher Name zuerst. Manche Einträge haben nur eins der Felder.
    private static ProductSuggestionDto? ToSuggestion(Product? product)
    {
        var name = new[] { product?.ProductNameDe, product?.ProductName, product?.GenericNameDe }
            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        if (product is null || name is null)
            return null;

        MeasuringUnit? unit = product.ProductQuantityUnit?.ToLowerInvariant() switch
        {
            "g" => MeasuringUnit.Gram,
            "ml" => MeasuringUnit.Milliliter,
            _ => null,
        };
        var hasSize = unit is not null && product.ProductQuantity > 0;

        // "Ferrero,Nutella" → die erste Marke reicht.
        var brand = product.Brands?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return new ProductSuggestionDto(name.Trim(), brand, hasSize ? product.ProductQuantity : null, hasSize ? unit : null);
    }

    private sealed record Response(Product? Product);

    private sealed record Product(
        string? ProductName,
        string? ProductNameDe,
        string? GenericNameDe,
        string? Brands,
        decimal? ProductQuantity,
        string? ProductQuantityUnit);
}
