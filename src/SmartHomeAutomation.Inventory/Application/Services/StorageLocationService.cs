using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.StorageLocations;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class StorageLocationService(InventoryDbContext db) : IStorageLocationService
{
    public async Task<IReadOnlyList<StorageLocationDto>> GetAllAsync(CancellationToken ct = default)
    {
        var locations = await db.StorageLocations.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct);
        return locations.Select(l => l.ToDto()).ToList();
    }

    public async Task<StorageLocationDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var location = await db.StorageLocations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);
        return location?.ToDto();
    }

    public async Task<StorageLocationDto> CreateAsync(CreateStorageLocationRequest request, CancellationToken ct = default)
    {
        var location = new StorageLocation(request.Name, request.Kind);
        await EnsureUniqueNameAsync(location.Id, location.Name, ct);

        db.StorageLocations.Add(location);
        await db.SaveChangesAsync(ct);
        return location.ToDto();
    }

    public async Task<StorageLocationDto?> UpdateAsync(Guid id, UpdateStorageLocationRequest request, CancellationToken ct = default)
    {
        var location = await db.StorageLocations.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null)
            return null;

        location.Rename(request.Name);
        location.ChangeKind(request.Kind);

        await EnsureUniqueNameAsync(location.Id, location.Name, ct);
        await db.SaveChangesAsync(ct);
        return location.ToDto();
    }

    // Liegt dort noch Bestand, wird nicht gelöscht (409). Der FK (Restrict) würde das auch verhindern,
    // aber nur mit einem unlesbaren Datenbankfehler (500).
    // Produkte mit diesem Ort als Standard verlieren ihn nur (FK mit ON DELETE SET NULL, siehe ProductConfiguration).
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var location = await db.StorageLocations.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null)
            return false;

        var entries = await db.StockEntries.CountAsync(e => e.StorageLocationId == id, ct);
        if (entries > 0)
            throw new ConflictException(T($"In '{location.Name}' liegen noch {entries} Chargen. Erst umlagern oder verbrauchen."));

        db.StorageLocations.Remove(location);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // "Name eindeutig" betrifft mehrere Lagerorte, deshalb prüft das der Service und nicht die Entity.
    // Der Unique-Index in der DB ist die letzte Absicherung.
    private async Task EnsureUniqueNameAsync(Guid id, string name, CancellationToken ct)
    {
        if (await db.StorageLocations.AnyAsync(l => l.Id != id && l.Name == name, ct))
            throw new ConflictException(T($"Ein Lagerort mit dem Namen '{name}' existiert bereits."));
    }
}
