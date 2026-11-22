namespace SmartHomeAutomation.Inventory.Contracts.Variants;

// PackageSize ist in der DefaultUnit des Produkts angegeben.
// BarcodeCount/ReceiptAliasCount: woran die Variante erkannt wird. Zeigt beim Umhängen und Löschen, was mitgeht.
public sealed record ProductVariantDto(
    Guid Id,
    Guid ProductId,
    string Name,
    decimal? PackageSize,
    string? Brand,
    int BarcodeCount,
    int ReceiptAliasCount);
