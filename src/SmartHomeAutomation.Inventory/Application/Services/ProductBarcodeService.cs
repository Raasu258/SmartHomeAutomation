using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductBarcodeService(InventoryDbContext db, IProductLookup lookup) : IProductBarcodeService
{
    public async Task<BarcodeScanDto> ScanAsync(string code, Guid? storeId = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        code = Gtin.Normalize(code);
        var kind = ProductBarcode.KindOf(code);

        var matches = await FindMatchesAsync(
            db.ProductBarcodes.Where(b => b.Code == code && (kind == BarcodeKind.Gtin || storeId == null || b.StoreId == storeId)), ct);
        if (matches.Count > 0 || kind == BarcodeKind.StoreCode)
            return new BarcodeScanDto(code, kind, matches, null, ExternalLookupStatus.NotNeeded);

        var (status, suggestion) = await lookup.FindAsync(code, ct);
        return new BarcodeScanDto(code, kind, [], suggestion, status);
    }

    public async Task<BarcodeMatchDto> AssignAsync(AssignBarcodeRequest request, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Code);

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ProductId, ct)
            ?? throw new ArgumentException(T($"Produkt {request.ProductId} existiert nicht."));

        // Ob ein Laden nötig ist, sagt der Code selbst. Der Nutzer muss den Unterschied nicht kennen.
        var storeId = ProductBarcode.KindOf(Gtin.Normalize(request.Code)) == BarcodeKind.Gtin ? null : request.StoreId;
        if (storeId is { } id && !await db.Stores.AnyAsync(s => s.Id == id, ct))
            throw new ArgumentException(T($"Laden {id} existiert nicht."));

        // Der Konstruktor prüft Name, Marke und Größe. Gibt es die Variante schon, wird sie verwendet.
        var variant = new ProductVariant(product.Id, request.VariantName, PackageSizeFor(request, product.DefaultUnit), request.Brand);
        if (await db.ProductVariants.FirstOrDefaultAsync(v => v.ProductId == product.Id && v.Name == variant.Name, ct) is { } existing)
            variant = existing;
        else
            db.ProductVariants.Add(variant);

        var barcode = new ProductBarcode(variant.Id, request.Code, storeId);
        await EnsureUniqueAsync(barcode, ct);
        db.ProductBarcodes.Add(barcode);

        // Variante und Barcode in einem SaveChanges: Es bleibt nie eine Variante ohne ihren Code zurück.
        await db.SaveChangesAsync(ct);
        return (await FindMatchesAsync(db.ProductBarcodes.Where(b => b.Id == barcode.Id), ct)).Single();
    }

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

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        await db.ProductBarcodes.Where(b => b.Id == id).ExecuteDeleteAsync(ct) > 0;

    // Passt die Einheit nicht zum Produkt (Gramm bei "Stück"), bleibt die Größe leer statt falsch.
    private static decimal? PackageSizeFor(AssignBarcodeRequest request, MeasuringUnit productUnit) =>
        request is { PackageAmount: { } amount, PackageUnit: { } unit }
        && MeasuringUnitConversion.TryConvert(amount, unit, productUnit, out var size)
        && decimal.Round(size, Quantity.Scale) is > 0 and var rounded
            ? rounded
            : null;

    private async Task<IReadOnlyList<BarcodeMatchDto>> FindMatchesAsync(IQueryable<ProductBarcode> barcodes, CancellationToken ct)
    {
        var rows = await (
                from b in barcodes.AsNoTracking()
                join v in db.ProductVariants.AsNoTracking() on b.VariantId equals v.Id
                join p in db.Products.AsNoTracking() on v.ProductId equals p.Id
                orderby p.Name
                select new { Barcode = b, Product = p })
            .ToListAsync(ct);

        // Eigene Abfrage: SelectDto zählt Codes und Bon-Texte in Unterabfragen, das kann EF nicht in den Join einbauen.
        var variantIds = rows.Select(r => r.Barcode.VariantId).ToList();
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(v => variantIds.Contains(v.Id))
            .SelectDto(db)
            .ToDictionaryAsync(v => v.Id, ct);

        return rows.Select(r => new BarcodeMatchDto(r.Barcode.ToDto(), variants[r.Barcode.VariantId], r.Product.ToDto())).ToList();
    }

    // Der Unique-Index (Code, StoreId) ist die letzte Absicherung. Hier gibt es vorher eine verständliche Meldung.
    private async Task EnsureUniqueAsync(ProductBarcode barcode, CancellationToken ct)
    {
        var owner = await FindMatchesAsync(db.ProductBarcodes.Where(b => b.Code == barcode.Code && b.StoreId == barcode.StoreId), ct);
        if (owner.Count > 0)
            throw new ConflictException(T($"Der Code '{barcode.Code}' gehört bereits zu '{owner[0].Product.Name} ({owner[0].Variant.Name})'."));
    }
}
