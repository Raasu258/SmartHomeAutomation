using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.UI.Api;

public sealed class ReceiptsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/receipts";

    // Foto oder PDF rein, Zeilenvorschläge zurück. Die Datei selbst wird serverseitig nicht gespeichert.
    public Task<ReceiptExtractResultDto> ExtractAsync(byte[] data, string contentType, string fileName, CancellationToken ct = default) =>
        PostFileAsync<ReceiptExtractResultDto>($"{Base}/extract", data, contentType, fileName, ct);

    // Pro Text eine Produkt-Id oder null, in derselben Reihenfolge.
    public Task<IReadOnlyList<Guid?>> MatchAsync(MatchReceiptLinesRequest request, CancellationToken ct = default) =>
        PostAsync<IReadOnlyList<Guid?>>($"{Base}/match", request, ct);

    public Task RememberAliasesAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default) =>
        PostAsync($"{Base}/aliases", request, ct);
}
