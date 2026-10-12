using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductBarcodeService
{
    // null = Produkt existiert nicht (→ 404). Leere Liste = Produkt ohne Barcodes.
    Task<IReadOnlyList<ProductBarcodeDto>?> GetForProductAsync(Guid productId, CancellationToken ct = default);
    Task<ProductBarcodeDto?> GetByIdAsync(Guid id, CancellationToken ct = default);

    // null = Produkt existiert nicht.
    Task<ProductBarcodeDto?> AddAsync(Guid productId, CreateProductBarcodeRequest request, CancellationToken ct = default);
    Task<ProductBarcodeDto?> UpdateAsync(Guid id, UpdateProductBarcodeRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    // Für den Scan. Mit storeId: GTIN-Treffer + Codes dieses Ladens. Ohne: GTIN-Treffer + Codes aller Läden.
    // Mehrere Treffer sind möglich, wenn derselbe interne Code in mehreren Läden etwas anderes bedeutet.
    Task<IReadOnlyList<BarcodeMatchDto>> LookupAsync(string code, Guid? storeId, CancellationToken ct = default);
}
