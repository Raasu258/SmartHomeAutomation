using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartHomeAutomation.Api.Barcodes;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Api.Endpoints;

// Ablauf beim Scannen:
//   1. (nur mit Foto) POST /read-photo   Foto → Code
//   2. GET /scan/{code}                  Code → bekannter Artikel oder Vorschlag
//   3. (nur unbekannt) POST /            Code einem Produkt zuordnen
// Eingelagert wird danach über POST /api/inventory/stock.
internal static class BarcodeEndpoints
{
    public static IEndpointRouteBuilder MapBarcodeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/barcodes").WithTags("Inventory: Barcodes");
        group.MapPost("/read-photo", ReadPhoto)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(BarcodePhotoReader.MaxUploadBytes + 64 * 1024));
        group.MapGet("/scan/{code}", Scan);
        group.MapPost("/", Assign);
        group.MapDelete("/{id:guid}", Delete);

        app.MapGet("/api/inventory/variants/{variantId:guid}/barcodes", GetForVariant).WithTags("Inventory: Barcodes");

        return app;
    }

    private static async Task<Ok<BarcodePhotoDto>> ReadPhoto(IFormFile file, BarcodePhotoReader reader, CancellationToken ct) =>
        TypedResults.Ok(new BarcodePhotoDto(reader.Read(await file.ReadBytesAsync(BarcodePhotoReader.MaxUploadBytes, ct))));

    // "Unbekannt" ist beim Scannen ein normales Ergebnis und kein 404.
    private static async Task<Ok<BarcodeScanDto>> Scan(
        string code, IProductBarcodeService barcodes, CancellationToken ct, Guid? storeId = null) =>
        TypedResults.Ok(await barcodes.ScanAsync(code, storeId, ct));

    private static async Task<Ok<BarcodeMatchDto>> Assign(
        AssignBarcodeRequest request, IProductBarcodeService barcodes, CancellationToken ct) =>
        TypedResults.Ok(await barcodes.AssignAsync(request, ct));

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<IReadOnlyList<ProductBarcodeDto>>, NotFound>> GetForVariant(
        Guid variantId, IProductBarcodeService barcodes, CancellationToken ct) =>
        await barcodes.GetForVariantAsync(variantId, ct) is { } list ? TypedResults.Ok(list) : TypedResults.NotFound();
}
