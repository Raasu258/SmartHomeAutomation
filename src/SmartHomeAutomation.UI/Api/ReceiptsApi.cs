using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.UI.Api;

public sealed class ReceiptsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/receipts";

    // Foto oder PDF rein, Zeilenvorschläge zurück. Die Datei selbst wird serverseitig nicht gespeichert.
    public Task<ReceiptExtractResultDto> ExtractAsync(byte[] data, string contentType, string fileName, CancellationToken ct = default) =>
        PostFileAsync<ReceiptExtractResultDto>($"{Base}/extract", data, contentType, fileName, ct);

    // Pro Text ein Vorschlag oder null, in derselben Reihenfolge.
    public Task<IReadOnlyList<ReceiptLineMatchDto?>> MatchAsync(MatchReceiptLinesRequest request, CancellationToken ct = default) =>
        PostAsync<IReadOnlyList<ReceiptLineMatchDto?>>($"{Base}/match", request, ct);

    public Task RememberAliasesAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default) =>
        PostAsync($"{Base}/aliases", request, ct);

    // "Fehlende anlegen": pro Eintrag Produkt (oder bestehendes mit passendem Namen) und Variante, gleiche Reihenfolge.
    public Task<IReadOnlyList<ReceiptProductResultDto>> CreateProductsAsync(CreateReceiptProductsRequest request, CancellationToken ct = default) =>
        PostAsync<IReadOnlyList<ReceiptProductResultDto>>($"{Base}/products", request, ct);
}
