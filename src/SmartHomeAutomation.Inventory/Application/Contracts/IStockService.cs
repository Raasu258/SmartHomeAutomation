using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IStockService
{
    // Alle Chargen, zuerst ablaufende zuerst. productId/locationId schränken ein, null = alle.
    Task<IReadOnlyList<StockEntryDto>> GetAllAsync(Guid? productId = null, Guid? locationId = null, CancellationToken ct = default);
    Task<StockEntryDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StockEntryDto> AddAsync(AddToStockRequest request, CancellationToken ct = default);
}
