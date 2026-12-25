using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.Variants;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductVariantService(InventoryDbContext db) : IProductVariantService
{
    public async Task<IReadOnlyList<ProductVariantDto>> GetAllAsync(Guid? productId = null, CancellationToken ct = default)
    {
        IQueryable<ProductVariant> query = db.ProductVariants.AsNoTracking();
        if (productId is { } id)
            query = query.Where(v => v.ProductId == id);

        return await query.OrderBy(v => v.Name).SelectDto(db).ToListAsync(ct);
    }

    public Task<ProductVariantDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.ProductVariants.AsNoTracking().Where(v => v.Id == id).SelectDto(db).FirstOrDefaultAsync(ct);

    public async Task<ProductVariantDto?> CreateAsync(Guid productId, CreateProductVariantRequest request, CancellationToken ct = default)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
            return null;

        var variant = new ProductVariant(productId, request.Name, request.PackageSize, request.Brand);
        await EnsureUniqueNameAsync(variant, ct);

        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(variant.Id, ct);
    }

    public async Task<ProductVariantDto?> UpdateAsync(Guid id, UpdateProductVariantRequest request, CancellationToken ct = default)
    {
        var variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
            return null;

        variant.Rename(request.Name);
        variant.ChangeDetails(request.PackageSize, request.Brand);
        await EnsureUniqueNameAsync(variant, ct);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(variant.Id, ct);
    }

    public async Task<ProductVariantDto?> MoveAsync(Guid id, MoveProductVariantRequest request, CancellationToken ct = default)
    {
        var variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
            return null;
        if (variant.ProductId == request.ProductId)
            return await GetByIdAsync(variant.Id, ct);

        // Unbekanntes Ziel ist eine ungültige Eingabe im Body (→ 400), die Variante selbst gibt es ja.
        var units = await db.Products
            .Where(p => p.Id == variant.ProductId || p.Id == request.ProductId)
            .ToDictionaryAsync(p => p.Id, p => p.DefaultUnit, ct);
        if (!units.TryGetValue(request.ProductId, out var targetUnit))
            throw new ArgumentException(T($"Produkt '{request.ProductId}' existiert nicht."), nameof(request.ProductId));

        variant.ConvertPackageSize(units[variant.ProductId], targetUnit);
        variant.MoveTo(request.ProductId);
        await EnsureUniqueNameAsync(variant, ct);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(variant.Id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
            return false;

        db.ProductVariants.Remove(variant);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Der Unique-Index (ProductId, Name) ist die letzte Absicherung. Hier gibt es vorher eine verständliche Meldung.
    private async Task EnsureUniqueNameAsync(ProductVariant variant, CancellationToken ct)
    {
        var owner = await (
                from v in db.ProductVariants
                join p in db.Products on v.ProductId equals p.Id
                where v.Id != variant.Id && v.ProductId == variant.ProductId && v.Name == variant.Name
                select p)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (owner is not null)
            throw new ConflictException(T($"'{owner.DisplayName}' hat schon eine Variante '{variant.Name}'."));
    }
}
