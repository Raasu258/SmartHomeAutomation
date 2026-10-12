namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Ohne StoreId → GTIN (Normalfall). Mit StoreId → laden-interner Code.
public sealed record CreateProductBarcodeRequest(
    string Code,
    Guid? StoreId,
    decimal? PackageSize,
    string? Brand);
