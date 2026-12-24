using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Api.Endpoints;

// Ablauf:
//   1. POST /read    Foto/PDF → Laden und Artikelzeilen mit Produkt-Vorschlägen. Speichert nichts.
//   2. POST /match   (nur wenn der Nutzer den Laden ändert) Vorschläge für den neuen Laden
//   3. POST /book    vom Nutzer geprüfte Zeilen einlagern
internal static class ReceiptEndpoints
{
    public static IEndpointRouteBuilder MapReceiptEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/receipts").WithTags("Inventory: Kassenzettel");
        group.MapPost("/read", Read)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ReceiptTextReader.MaxUploadBytes + 64 * 1024));
        group.MapPost("/match", Match);
        group.MapPost("/book", Book);

        return app;
    }

    private sealed record BookResult(int Booked);

    private static async Task<Ok<ReceiptDto>> Read(
        IFormFile file, ReceiptTextReader reader, IStoreService stores, IReceiptService receipts, CancellationToken ct)
    {
        var bytes = await file.ReadBytesAsync(ReceiptTextReader.MaxUploadBytes, ct);
        var rows = reader.ReadRows(bytes, file.ContentType);
        var items = ReceiptParser.Parse(rows);
        var store = ReceiptStoreDetector.Detect(rows, await stores.GetAllAsync(ct));
        var matches = await receipts.MatchAsync(store?.Id, items.Select(i => i.Text).ToList(), ct);

        var lines = items.Zip(matches, (item, match) =>
            new ReceiptLineDto(item.Text, item.Price, item.Quantity, item.Unit, match)).ToList();
        return TypedResults.Ok(new ReceiptDto(store?.Id, store?.Name, lines));
    }

    private static async Task<Ok<IReadOnlyList<ReceiptMatchDto?>>> Match(
        MatchReceiptRequest request, IReceiptService receipts, CancellationToken ct) =>
        TypedResults.Ok(await receipts.MatchAsync(request.StoreId, request.Texts, ct));

    private static async Task<Ok<BookResult>> Book(
        BookReceiptRequest request, IReceiptService receipts, CancellationToken ct) =>
        TypedResults.Ok(new BookResult(await receipts.BookAsync(request, ct)));
}
