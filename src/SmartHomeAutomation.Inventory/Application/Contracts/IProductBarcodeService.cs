using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductBarcodeService
{
    // Was ist das für ein Code? Sucht erst lokal, bei einem unbekannten GTIN danach bei Open Food Facts.
    // storeId schränkt laden-interne Codes auf einen Laden ein. Für GTINs ist sie egal, die gelten überall.
    Task<BarcodeScanDto> ScanAsync(string code, Guid? storeId = null, CancellationToken ct = default);

    // Unbekannten Code einem Produkt zuordnen. Schon vergebener Code: ConflictException.
    Task<BarcodeMatchDto> AssignAsync(AssignBarcodeRequest request, CancellationToken ct = default);

    // null = Variante existiert nicht (→ 404). Leere Liste = Variante ohne Barcodes.
    Task<IReadOnlyList<ProductBarcodeDto>?> GetForVariantAsync(Guid variantId, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
