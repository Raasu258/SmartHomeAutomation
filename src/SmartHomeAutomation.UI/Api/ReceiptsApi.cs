using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.UI.Api;

public sealed class ReceiptsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    // Einmalig: Foto oder PDF rein, Zeilenvorschläge zurück. Nichts davon wird serverseitig gespeichert.
    public Task<ReceiptExtractResultDto> ExtractAsync(byte[] data, string contentType, string fileName, CancellationToken ct = default) =>
        PostFileAsync<ReceiptExtractResultDto>("api/inventory/receipts/extract", data, contentType, fileName, ct);
}
