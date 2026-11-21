using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class BarcodeEndpoints
{
    private const string GetBarcodeById = nameof(GetBarcodeById);

    public static IEndpointRouteBuilder MapBarcodeEndpoints(this IEndpointRouteBuilder app)
    {
        // Anlegen und Auflisten hängen am Produkt, weil ein Barcode ohne Produkt nicht existiert.
        var perProduct = app.MapGroup("/api/inventory/products/{productId:guid}/barcodes").WithTags("Inventory: Barcodes");
        perProduct.MapGet("/", GetForProduct);
        perProduct.MapPost("/", Add);

        var group = app.MapGroup("/api/inventory/barcodes").WithTags("Inventory: Barcodes");
        group.MapGet("/lookup/{code}", Lookup);
        group.MapGet("/external/{code}", LookupExternal);
        group.MapGet("/{id:guid}", GetById).WithName(GetBarcodeById);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Results<Ok<IReadOnlyList<ProductBarcodeDto>>, NotFound>> GetForProduct(
        Guid productId, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.GetForProductAsync(productId, ct) is { } list ? TypedResults.Ok(list) : TypedResults.NotFound();

    private static async Task<Results<CreatedAtRoute<ProductBarcodeDto>, NotFound>> Add(
        Guid productId, CreateProductBarcodeRequest request, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.AddAsync(productId, request, ct) is { } barcode
            ? TypedResults.CreatedAtRoute(barcode, GetBarcodeById, new { id = barcode.Id })
            : TypedResults.NotFound();

    // Leere Liste statt 404: "Code unbekannt" ist beim Scannen ein normales Ergebnis, kein Fehler.
    private static async Task<Ok<IReadOnlyList<BarcodeMatchDto>>> Lookup(
        string code, IProductBarcodeService barcodes, CancellationToken ct, Guid? storeId = null) =>
        TypedResults.Ok(await barcodes.LookupAsync(code, storeId, ct));

    // Nur sinnvoll für GTINs. Wird vom Client nur aufgerufen, wenn der lokale Scan nichts findet.
    private static async Task<Results<Ok<ExternalProductSuggestionDto>, NotFound>> LookupExternal(
        string code, IExternalProductLookupService external, CancellationToken ct) =>
        await external.LookupAsync(code, ct) is { } suggestion ? TypedResults.Ok(suggestion) : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductBarcodeDto>, NotFound>> GetById(
        Guid id, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.GetByIdAsync(id, ct) is { } barcode ? TypedResults.Ok(barcode) : TypedResults.NotFound();

    private static async Task<Results<Ok<ProductBarcodeDto>, NotFound>> Update(
        Guid id, UpdateProductBarcodeRequest request, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.UpdateAsync(id, request, ct) is { } barcode ? TypedResults.Ok(barcode) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
