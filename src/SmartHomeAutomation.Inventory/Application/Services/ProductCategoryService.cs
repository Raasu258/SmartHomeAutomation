using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.Categories;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductCategoryService(InventoryDbContext db) : IProductCategoryService
{
    public async Task<IReadOnlyList<ProductCategoryDto>> GetAllAsync(CancellationToken ct = default)
    {
        var categories = await db.ProductCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
        return categories.Select(c => c.ToDto()).ToList();
    }

    public async Task<ProductCategoryDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var category = await db.ProductCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        return category?.ToDto();
    }

    public async Task<ProductCategoryDto> CreateAsync(CreateProductCategoryRequest request, CancellationToken ct = default)
    {
        var category = new ProductCategory(request.Name);
        await EnsureUniqueNameAsync(category.Id, category.Name, ct);

        db.ProductCategories.Add(category);
        await db.SaveChangesAsync(ct);
        return category.ToDto();
    }

    public async Task<ProductCategoryDto?> UpdateAsync(Guid id, UpdateProductCategoryRequest request, CancellationToken ct = default)
    {
        var category = await db.ProductCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null)
            return null;

        category.Rename(request.Name);

        await EnsureUniqueNameAsync(category.Id, category.Name, ct);
        await db.SaveChangesAsync(ct);
        return category.ToDto();
    }

    // Produkte dieser Kategorie bleiben, sie verlieren nur die Kategorie (FK mit ON DELETE SET NULL, siehe ProductConfiguration).
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var category = await db.ProductCategories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null)
            return false;

        db.ProductCategories.Remove(category);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // "Name eindeutig" betrifft mehrere Kategorien, deshalb prüft das der Service und nicht die Entity.
    // Der Unique-Index in der DB ist die letzte Absicherung.
    private async Task EnsureUniqueNameAsync(Guid id, string name, CancellationToken ct)
    {
        if (await db.ProductCategories.AnyAsync(c => c.Id != id && c.Name == name, ct))
            throw new ConflictException(T($"Eine Kategorie mit dem Namen '{name}' existiert bereits."));
    }
}
