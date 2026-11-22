using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Variants;

namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Pro Eintrag von CreateReceiptProductsRequest, gleiche Reihenfolge. ProductCreated false = bestehendes Produkt
// mit passendem Namen verwendet. Das UI sagt das an, damit der Nutzer falsche Treffer umhängen kann.
public sealed record ReceiptProductResultDto(ProductDto Product, ProductVariantDto Variant, bool ProductCreated, bool VariantCreated);
