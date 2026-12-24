using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IStockService
{
    // Alle Chargen, zuerst ablaufende zuerst. productId/locationId schränken ein, null = alle.
    Task<IReadOnlyList<StockEntryDto>> GetAllAsync(Guid? productId = null, Guid? locationId = null, CancellationToken ct = default);
    Task<StockEntryDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StockEntryDto> AddAsync(AddToStockRequest request, CancellationToken ct = default);

    // Verbrauchen über alle Chargen des Produkts. false = Produkt unbekannt.
    // Zu wenig freier Bestand: ConflictException, dann wird nichts abgezogen.
    Task<bool> ConsumeAsync(Guid productId, ConsumeStockRequest request, CancellationToken ct = default);

    // Frei = Bestand minus Reservierungen, in der DefaultUnit. Enthält jede angefragte Id, unbekannte mit 0.
    Task<IReadOnlyDictionary<Guid, decimal>> GetFreeAmountsAsync(IEnumerable<Guid> productIds, CancellationToken ct = default);

    // Einen Teil einer bestimmten Charge wegwerfen. false = Charge unbekannt.
    Task<bool> DiscardAsync(Guid id, DiscardStockRequest request, CancellationToken ct = default);

    // Eine Charge komplett ausbuchen (weggeworfen, verschenkt). false = Charge unbekannt.
    Task<bool> RemoveAsync(Guid id, CancellationToken ct = default);

    // Menge und MHD einer Charge richtigstellen. null = Charge unbekannt.
    Task<StockEntryDto?> CorrectAsync(Guid id, CorrectStockEntryRequest request, CancellationToken ct = default);

    // Eine Charge an einen anderen Lagerort umbuchen. null = Charge unbekannt.
    Task<StockEntryDto?> MoveAsync(Guid id, MoveStockEntryRequest request, CancellationToken ct = default);

    // Verlauf, neueste zuerst. productId null = alle Produkte, take = höchstens so viele Zeilen.
    Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(Guid? productId = null, int take = 100, CancellationToken ct = default);
}
