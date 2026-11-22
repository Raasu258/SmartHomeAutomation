using SmartHomeAutomation.Inventory.Contracts.Variants;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class ProductVariantMappings
{
    // Als Projektion statt ToDto-Methode, damit EF die Zählungen als Unterabfragen in dasselbe SQL schreibt.
    public static IQueryable<ProductVariantDto> SelectDto(this IQueryable<ProductVariant> variants, InventoryDbContext db) =>
        variants.Select(v => new ProductVariantDto(
            v.Id,
            v.ProductId,
            v.Name,
            v.PackageSize,
            v.Brand,
            db.ProductBarcodes.Count(b => b.VariantId == v.Id),
            db.ProductReceiptAliases.Count(a => a.VariantId == v.Id)));
}
