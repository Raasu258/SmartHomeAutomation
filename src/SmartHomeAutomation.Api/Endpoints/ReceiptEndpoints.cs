using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Api.Endpoints;

// Einmalig: Foto oder PDF hochladen, Zeilen zurückbekommen. Nichts wird gespeichert, gebucht wird über
// die normalen Produkt-/Bestand-Endpunkte, sobald der Nutzer jede Zeile im UI bestätigt hat.
internal static class ReceiptEndpoints
{
    public static IEndpointRouteBuilder MapReceiptEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/inventory/receipts/extract", Extract)
            .WithTags("Inventory: Receipts")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(ReceiptExtractor.MaxUploadBytes + 64 * 1024));

        return app;
    }

    private static async Task<Ok<ReceiptExtractResultDto>> Extract(IFormFile file, ReceiptExtractor extractor, CancellationToken ct)
    {
        if (file.Length > ReceiptExtractor.MaxUploadBytes)
            throw new ArgumentException($"Die Datei ist zu groß (höchstens {ReceiptExtractor.MaxUploadBytes / 1024 / 1024} MB).");

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);

        return TypedResults.Ok(extractor.Extract(buffer.ToArray(), file.ContentType));
    }
}
