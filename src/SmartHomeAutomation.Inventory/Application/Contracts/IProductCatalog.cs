using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductCatalog
{
    Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct = default);
    Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default);

    // Für andere Module (Kitchen): viele Produkte in einer Abfrage statt N einzelner.
    Task<IReadOnlyDictionary<Guid, ProductDto>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);

    // categoryId: nur Produkte dieser Kategorie. null = alle.
    Task<IReadOnlyList<ProductDto>> GetAllAsync(
        bool foodOnly = false, bool includeArchived = false, Guid? categoryId = null, ProductOrigin? origin = null, CancellationToken ct = default);
    Task<ProductDto?> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default);
    Task<bool> ArchiveAsync(Guid id, CancellationToken ct = default);
    Task<bool> RestoreAsync(Guid id, CancellationToken ct = default);

    // Endgültig löschen, wenn kein Bestand und in keinem Rezept. Sonst archivieren und vormerken.
    // Seed-Produkte: ConflictException, die können nur archiviert werden.
    Task<ProductDeletionResult> DeleteAsync(Guid id, CancellationToken ct = default);

    // Löscht alle vorgemerkten Produkte, die inzwischen frei sind. Rückgabe: Anzahl gelöschter Produkte.
    Task<int> PurgePendingDeletionsAsync(CancellationToken ct = default);
}
