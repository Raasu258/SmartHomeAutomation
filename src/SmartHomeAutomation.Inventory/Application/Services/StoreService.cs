using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.Stores;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class StoreService(InventoryDbContext db) : IStoreService
{
    public async Task<IReadOnlyList<StoreDto>> GetAllAsync(CancellationToken ct = default)
    {
        var stores = await db.Stores.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        return stores.Select(s => s.ToDto()).ToList();
    }

    public async Task<StoreDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        return store?.ToDto();
    }

    public async Task<StoreDto> CreateAsync(CreateStoreRequest request, CancellationToken ct = default)
    {
        var store = new Store(request.Name);
        await EnsureUniqueNameAsync(store.Id, store.Name, ct);

        db.Stores.Add(store);
        await db.SaveChangesAsync(ct);
        return store.ToDto();
    }

    public async Task<StoreDto?> UpdateAsync(Guid id, UpdateStoreRequest request, CancellationToken ct = default)
    {
        var store = await db.Stores.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (store is null)
            return null;

        store.Rename(request.Name);

        await EnsureUniqueNameAsync(store.Id, store.Name, ct);
        await db.SaveChangesAsync(ct);
        return store.ToDto();
    }

    // Laden-Codes ohne Laden wären bedeutungslos. Deshalb verweigern statt still mitlöschen.
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var store = await db.Stores.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (store is null)
            return false;

        var codeCount = await db.ProductBarcodes.CountAsync(b => b.StoreId == id, ct);
        if (codeCount > 0)
            throw new ConflictException(T($"An '{store.Name}' hängen noch {codeCount} Laden-Codes. Erst diese löschen."));

        db.Stores.Remove(store);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task EnsureUniqueNameAsync(Guid id, string name, CancellationToken ct)
    {
        if (await db.Stores.AnyAsync(s => s.Id != id && s.Name == name, ct))
            throw new ConflictException(T($"Ein Laden mit dem Namen '{name}' existiert bereits."));
    }
}
