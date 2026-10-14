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
}
