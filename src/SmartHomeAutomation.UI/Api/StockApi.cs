using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.UI.Api;

public sealed class StockApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/stock";

    // Alle Chargen, zuerst ablaufende zuerst. Gefiltert wird auf der Bestand-Seite im Client.
    public Task<IReadOnlyList<StockEntryDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StockEntryDto>>(Base, ct);

    public Task<StockEntryDto> AddAsync(AddToStockRequest request, CancellationToken ct = default) =>
        PostAsync<StockEntryDto>(Base, request, ct);

    // Welche Chargen es trifft, entscheidet der Server (zuerst ablaufende zuerst). Zu wenig Bestand → ApiException (409).
    public Task ConsumeAsync(Guid productId, ConsumeStockRequest request, CancellationToken ct = default) =>
        PostAsync($"api/inventory/products/{productId}/consume", request, ct);

    // Einen Teil einer bestimmten Charge wegwerfen.
    public Task DiscardAsync(Guid id, DiscardStockRequest request, CancellationToken ct = default) =>
        PostAsync($"{Base}/{id}/discard", request, ct);

    // Nachgezählt: Menge und MHD richtigstellen.
    public Task<StockEntryDto> CorrectAsync(Guid id, CorrectStockEntryRequest request, CancellationToken ct = default) =>
        PutAsync<StockEntryDto>($"{Base}/{id}", request, ct);

    // Was laufende Jobs zurückgelegt haben, pro Produkt.
    public Task<IReadOnlyList<ProductAmount>> GetReservedAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductAmount>>($"{Base}/reserved", ct);

    // Verlauf eines Produkts, neueste zuerst.
    public Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(Guid productId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StockMovementDto>>($"{Base}/movements?productId={productId}", ct);

    // Eine Charge komplett ausbuchen.
    public Task RemoveAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);

    // Eine Charge an einen anderen Lagerort umbuchen.
    public Task<StockEntryDto> MoveAsync(Guid id, MoveStockEntryRequest request, CancellationToken ct = default) =>
        PostAsync<StockEntryDto>($"{Base}/{id}/move", request, ct);
}
