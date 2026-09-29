using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductCatalog(InventoryDbContext db) : IProductCatalog
{
    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        Product product = request.Food is { } food
            ? new FoodProduct(request.Name, request.DefaultUnit, food.Category, food.Diet, food.Allergens, request.Barcode)
            : new Product(request.Name, request.DefaultUnit, request.Barcode);

        await EnsureUniqueAsync(product.Id, product.Name, product.Barcode, ct);

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return product.ToDto();
    }

    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        return product?.ToDto();
    }

    public async Task<IReadOnlyDictionary<Guid, ProductDto>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return new Dictionary<Guid, ProductDto>();

        var products = await db.Products.AsNoTracking().Where(p => idList.Contains(p.Id)).ToListAsync(ct);
        return products.ToDictionary(p => p.Id, p => p.ToDto());
    }

    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(bool foodOnly = false, bool includeArchived = false, CancellationToken ct = default)
    {
        IQueryable<Product> query = foodOnly ? db.Products.OfType<FoodProduct>() : db.Products;
        if (!includeArchived)
            query = query.Where(p => !p.IsArchived);

        var products = await query.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        return products.Select(p => p.ToDto()).ToList();
    }

    public async Task<ProductDto?> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return null;

        product.Rename(request.Name);
        product.ChangeDefaultUnit(request.DefaultUnit);
        product.ChangeBarcode(request.Barcode);

        switch (product, request.Food)
        {
            case (FoodProduct food, { } details):
                food.ChangeFoodDetails(details.Category, details.Diet, details.Allergens ?? []);
                break;
            case (FoodProduct, null):
                throw new ArgumentException("Das Produkt ist ein Lebensmittel, 'food' muss angegeben werden.");
            case (_, not null):
                throw new ArgumentException("Das Produkt ist kein Lebensmittel, 'food' ist nicht erlaubt.");
        }

        await EnsureUniqueAsync(product.Id, product.Name, product.Barcode, ct);
        await db.SaveChangesAsync(ct);
        return product.ToDto();
    }

    public Task<bool> ArchiveAsync(Guid id, CancellationToken ct = default) =>
        SetArchivedAsync(id, archived: true, ct);

    public Task<bool> RestoreAsync(Guid id, CancellationToken ct = default) =>
        SetArchivedAsync(id, archived: false, ct);

    private async Task<bool> SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return false;

        if (archived) product.Archive();
        else product.Restore();

        await db.SaveChangesAsync(ct);
        return true;
    }

    // Die Unique-Indizes in der DB sind die letzte Absicherung. Diese Prüfung liefert vorher eine verständliche Meldung.
    private async Task EnsureUniqueAsync(Guid id, string name, string? barcode, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Id != id && p.Name == name, ct))
            throw new ConflictException($"Ein Produkt mit dem Namen '{name}' existiert bereits.");

        if (barcode is not null && await db.Products.AnyAsync(p => p.Id != id && p.Barcode == barcode, ct))
            throw new ConflictException($"Ein Produkt mit dem Barcode '{barcode}' existiert bereits.");
    }
}
