using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.UI.Api;

public sealed class ReceiptsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/receipts";

    // Foto oder PDF rein, Artikelzeilen zurück. Der Server speichert dabei nichts.
    public Task<ReceiptDto> ReadAsync(byte[] data, string contentType, string fileName, CancellationToken ct = default) =>
        PostFileAsync<ReceiptDto>($"{Base}/read", data, contentType, fileName, ct);

    // Pro Text ein Vorschlag oder null, in derselben Reihenfolge.
    public Task<IReadOnlyList<ReceiptMatchDto?>> MatchAsync(MatchReceiptRequest request, CancellationToken ct = default) =>
        PostAsync<IReadOnlyList<ReceiptMatchDto?>>($"{Base}/match", request, ct);

    // Alles oder nichts: Bei einer ApiException ist keine Zeile gebucht.
    public Task BookAsync(BookReceiptRequest request, CancellationToken ct = default) =>
        PostAsync($"{Base}/book", request, ct);
}
