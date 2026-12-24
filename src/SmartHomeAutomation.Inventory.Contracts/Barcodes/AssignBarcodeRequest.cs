namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Einen unbekannten Code einem Produkt zuordnen. Legt die Variante an, falls das Produkt noch keine mit diesem Namen hat.
// StoreId nur für laden-interne Codes nötig, bei einem GTIN wird sie ignoriert.
// PackageUnit darf jede Einheit sein, der Server rechnet in die DefaultUnit des Produkts um.
public sealed record AssignBarcodeRequest(
    string Code,
    Guid? StoreId,
    Guid ProductId,
    string VariantName,
    string? Brand = null,
    decimal? PackageAmount = null,
    MeasuringUnit? PackageUnit = null);
