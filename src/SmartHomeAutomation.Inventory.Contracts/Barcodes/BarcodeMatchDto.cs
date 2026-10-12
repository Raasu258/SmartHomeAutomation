using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Ergebnis eines Scans: welcher Artikel, und zu welchem Produkt er gehört.
public sealed record BarcodeMatchDto(ProductBarcodeDto Barcode, ProductDto Product);
