using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductBarcodeService(InventoryDbContext db) : IProductBarcodeService
{
    public async Task<IReadOnlyList<ProductBarcodeDto>?> GetForVariantAsync(Guid variantId, CancellationToken ct = default)
    {
        if (!await db.ProductVariants.AnyAsync(v => v.Id == variantId, ct))
            return null;

        var barcodes = await db.ProductBarcodes.AsNoTracking()
            .Where(b => b.VariantId == variantId)
            .OrderBy(b => b.StoreId != null).ThenBy(b => b.Code)   // GTINs zuerst
            .ToListAsync(ct);
        return barcodes.Select(b => b.ToDto()).ToList();
    }

    public async Task<ProductBarcodeDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var barcode = await db.ProductBarcodes.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        return barcode?.ToDto();
    }

    public async Task<ProductBarcodeDto?> AddAsync(Guid variantId, CreateProductBarcodeRequest request, CancellationToken ct = default)
    {
        if (!await db.ProductVariants.AnyAsync(v => v.Id == variantId, ct))
            return null;

        // Unbekannter Laden ist eine ungültige Eingabe im Body (→ 400), kein fehlendes Hauptobjekt (→ 404).
        if (request.StoreId is { } storeId && !await db.Stores.AnyAsync(s => s.Id == storeId, ct))
            throw new ArgumentException($"Laden '{storeId}' existiert nicht.", nameof(request.StoreId));

        var barcode = new ProductBarcode(variantId, request.Code, request.StoreId);
        await EnsureUniqueAsync(barcode, ct);

        db.ProductBarcodes.Add(barcode);
        await db.SaveChangesAsync(ct);
        return barcode.ToDto();
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var barcode = await db.ProductBarcodes.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (barcode is null)
            return false;

        db.ProductBarcodes.Remove(barcode);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<BarcodeMatchDto>> LookupAsync(string code, Guid? storeId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            return [];

        // Gleiche Normalisierung wie beim Anlegen, sonst findet ein 12-stelliger Scan den 13-stelligen Eintrag nicht.
        code = Gtin.Normalize(code);

        var matches = await (
                from b in db.ProductBarcodes.AsNoTracking()
                join v in db.ProductVariants.AsNoTracking() on b.VariantId equals v.Id
                join p in db.Products.AsNoTracking() on v.ProductId equals p.Id
                where b.Code == code && (storeId == null || b.StoreId == null || b.StoreId == storeId)
                orderby b.StoreId != null
                select new { Barcode = b, Product = p })
            .ToListAsync(ct);
        if (matches.Count == 0)
            return [];

        var variantIds = matches.Select(m => m.Barcode.VariantId).Distinct().ToList();
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(v => variantIds.Contains(v.Id))
            .SelectDto(db)
            .ToDictionaryAsync(v => v.Id, ct);

        return matches
            .Select(m => new BarcodeMatchDto(m.Barcode.ToDto(), variants[m.Barcode.VariantId], m.Product.ToDto()))
            .ToList();
    }

    // Der Unique-Index (Code, StoreId) ist die letzte Absicherung. Hier gibt es vorher eine verständliche Meldung.
    private async Task EnsureUniqueAsync(ProductBarcode barcode, CancellationToken ct)
    {
        var owner = await (
                from b in db.ProductBarcodes
                join v in db.ProductVariants on b.VariantId equals v.Id
                join p in db.Products on v.ProductId equals p.Id
                where b.Code == barcode.Code && b.StoreId == barcode.StoreId
                select p.Name + " (" + v.Name + ")")
            .FirstOrDefaultAsync(ct);

        if (owner is not null)
            throw new ConflictException($"Der Code '{barcode.Code}' gehört bereits zu '{owner}'.");
    }
}
