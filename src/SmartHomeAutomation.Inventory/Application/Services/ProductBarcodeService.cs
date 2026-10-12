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
    public async Task<IReadOnlyList<ProductBarcodeDto>?> GetForProductAsync(Guid productId, CancellationToken ct = default)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
            return null;

        var barcodes = await db.ProductBarcodes.AsNoTracking()
            .Where(b => b.ProductId == productId)
            .OrderBy(b => b.StoreId != null).ThenBy(b => b.Code)   // GTINs zuerst
            .ToListAsync(ct);
        return barcodes.Select(b => b.ToDto()).ToList();
    }

    public async Task<ProductBarcodeDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var barcode = await db.ProductBarcodes.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, ct);
        return barcode?.ToDto();
    }

    public async Task<ProductBarcodeDto?> AddAsync(Guid productId, CreateProductBarcodeRequest request, CancellationToken ct = default)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
            return null;

        // Unbekannter Laden ist eine ungültige Eingabe im Body (→ 400), kein fehlendes Hauptobjekt (→ 404).
        if (request.StoreId is { } storeId && !await db.Stores.AnyAsync(s => s.Id == storeId, ct))
            throw new ArgumentException($"Laden '{storeId}' existiert nicht.", nameof(request.StoreId));

        var barcode = new ProductBarcode(productId, request.Code, request.StoreId, request.PackageSize, request.Brand);
        await EnsureUniqueAsync(barcode, ct);

        db.ProductBarcodes.Add(barcode);
        await db.SaveChangesAsync(ct);
        return barcode.ToDto();
    }

    public async Task<ProductBarcodeDto?> UpdateAsync(Guid id, UpdateProductBarcodeRequest request, CancellationToken ct = default)
    {
        var barcode = await db.ProductBarcodes.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (barcode is null)
            return null;

        barcode.ChangeDetails(request.PackageSize, request.Brand);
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
                join p in db.Products.AsNoTracking() on b.ProductId equals p.Id
                where b.Code == code && (storeId == null || b.StoreId == null || b.StoreId == storeId)
                orderby b.StoreId != null
                select new { Barcode = b, Product = p })
            .ToListAsync(ct);

        return matches.Select(m => new BarcodeMatchDto(m.Barcode.ToDto(), m.Product.ToDto())).ToList();
    }

    // Der Unique-Index (Code, StoreId) ist die letzte Absicherung. Hier gibt es vorher eine verständliche Meldung.
    private async Task EnsureUniqueAsync(ProductBarcode barcode, CancellationToken ct)
    {
        var owner = await (
                from b in db.ProductBarcodes
                join p in db.Products on b.ProductId equals p.Id
                where b.Code == barcode.Code && b.StoreId == barcode.StoreId
                select p.Name)
            .FirstOrDefaultAsync(ct);

        if (owner is not null)
            throw new ConflictException($"Der Code '{barcode.Code}' gehört bereits zu '{owner}'.");
    }
}
