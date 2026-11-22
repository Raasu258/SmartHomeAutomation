using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Api.Endpoints;

// Foto oder PDF hochladen, Zeilen samt erkanntem Laden und Produkt-Vorschlägen zurückbekommen. Die Datei wird nicht
// gespeichert, gebucht wird über die normalen Bestand-Endpunkte. Gespeichert wird nur, was der Nutzer beim Buchen
// zugeordnet hat (/aliases), damit derselbe Bon-Text im selben Laden beim nächsten Mal gleich erkannt wird,
// und was er per "Fehlende anlegen" ausdrücklich anlegen lässt (/products).
internal static class ReceiptEndpoints
{
    public static IEndpointRouteBuilder MapReceiptEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/receipts").WithTags("Inventory: Receipts");

        group.MapPost("/extract", Extract)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ReceiptExtractor.MaxUploadBytes + 64 * 1024));
        group.MapPost("/match", Match);
        group.MapPost("/aliases", RememberAliases);
        group.MapPost("/products", CreateProducts);

        return app;
    }

    private static async Task<Ok<ReceiptExtractResultDto>> Extract(
        IFormFile file, ReceiptExtractor extractor, IStoreService stores, IReceiptAliasService aliases, CancellationToken ct)
    {
        if (file.Length > ReceiptExtractor.MaxUploadBytes)
            throw new ArgumentException($"Die Datei ist zu groß (höchstens {ReceiptExtractor.MaxUploadBytes / 1024 / 1024} MB).");

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);

        var (receipt, source) = extractor.Extract(buffer.ToArray(), file.ContentType);
        var storeId = ReceiptStoreDetector.Detect(receipt.Header, await stores.GetAllAsync(ct));
        var matches = await aliases.MatchAsync(storeId, receipt.Lines.Select(l => l.Description).ToList(), ct);

        var lines = receipt.Lines
            .Select((l, i) => new ReceiptLineSuggestionDto(l.RawText, l.Description, l.Price, l.Quantity, l.Unit, l.UnitPrice, matches[i]))
            .ToList();
        return TypedResults.Ok(new ReceiptExtractResultDto(lines, source, storeId));
    }

    private static async Task<Ok<IReadOnlyList<ReceiptLineMatchDto?>>> Match(
        MatchReceiptLinesRequest request, IReceiptAliasService aliases, CancellationToken ct) =>
        TypedResults.Ok(await aliases.MatchAsync(request.StoreId, request.Texts, ct));

    private static async Task<NoContent> RememberAliases(
        RememberReceiptAliasesRequest request, IReceiptAliasService aliases, CancellationToken ct)
    {
        await aliases.RememberAsync(request, ct);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<IReadOnlyList<ReceiptProductResultDto>>> CreateProducts(
        CreateReceiptProductsRequest request, IReceiptAliasService aliases, CancellationToken ct) =>
        TypedResults.Ok(await aliases.CreateProductsAsync(request, ct));
}
