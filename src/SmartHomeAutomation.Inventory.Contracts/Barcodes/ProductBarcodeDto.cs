namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// StoreId ist genau dann gesetzt, wenn Kind == StoreCode.
// Packungsgröße und Marke stehen an der Variante (ProductVariantDto).
public sealed record ProductBarcodeDto(
    Guid Id,
    Guid VariantId,
    string Code,
    BarcodeKind Kind,
    Guid? StoreId);
