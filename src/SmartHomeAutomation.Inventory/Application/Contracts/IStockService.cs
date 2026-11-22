using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IStockService
{
    // Alle Chargen, zuerst ablaufende zuerst. productId/locationId schränken ein, null = alle.
    Task<IReadOnlyList<StockEntryDto>> GetAllAsync(Guid? productId = null, Guid? locationId = null, CancellationToken ct = default);
    Task<StockEntryDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StockEntryDto> AddAsync(AddToStockRequest request, CancellationToken ct = default);

    // Verbrauchen über alle Chargen des Produkts. false = Produkt unbekannt.
    // Zu wenig Bestand: ConflictException, dann wird nichts abgezogen.
    Task<bool> ConsumeAsync(Guid productId, ConsumeStockRequest request, CancellationToken ct = default);

    // Eine Charge komplett ausbuchen (weggeworfen, verschenkt). false = Charge unbekannt.
    Task<bool> RemoveAsync(Guid id, CancellationToken ct = default);

    // Eine Charge an einen anderen Lagerort umbuchen. null = Charge unbekannt.
    Task<StockEntryDto?> MoveAsync(Guid id, MoveStockEntryRequest request, CancellationToken ct = default);
}
