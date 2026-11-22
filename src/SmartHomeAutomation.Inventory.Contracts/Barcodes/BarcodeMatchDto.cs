using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Variants;

namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Ergebnis eines Scans: welcher Code, welche Variante (Packungsgröße) und zu welchem Produkt sie gehört.
public sealed record BarcodeMatchDto(ProductBarcodeDto Barcode, ProductVariantDto Variant, ProductDto Product);
