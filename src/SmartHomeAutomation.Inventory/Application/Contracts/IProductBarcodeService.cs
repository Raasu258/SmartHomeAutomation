using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductBarcodeService
{
    // null = Variante existiert nicht (→ 404). Leere Liste = Variante ohne Barcodes.
    Task<IReadOnlyList<ProductBarcodeDto>?> GetForVariantAsync(Guid variantId, CancellationToken ct = default);
    Task<ProductBarcodeDto?> GetByIdAsync(Guid id, CancellationToken ct = default);

    // null = Variante existiert nicht.
    Task<ProductBarcodeDto?> AddAsync(Guid variantId, CreateProductBarcodeRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    // Für den Scan. Mit storeId: GTIN-Treffer + Codes dieses Ladens. Ohne: GTIN-Treffer + Codes aller Läden.
    // Mehrere Treffer sind möglich, wenn derselbe interne Code in mehreren Läden etwas anderes bedeutet.
    Task<IReadOnlyList<BarcodeMatchDto>> LookupAsync(string code, Guid? storeId, CancellationToken ct = default);
}
