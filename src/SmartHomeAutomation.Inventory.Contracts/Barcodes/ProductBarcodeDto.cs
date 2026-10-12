namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// StoreId ist genau dann gesetzt, wenn Kind == StoreCode.
// PackageSize ist in der DefaultUnit des Produkts angegeben.
public sealed record ProductBarcodeDto(
    Guid Id,
    Guid ProductId,
    string Code,
    BarcodeKind Kind,
    Guid? StoreId,
    decimal? PackageSize,
    string? Brand);
