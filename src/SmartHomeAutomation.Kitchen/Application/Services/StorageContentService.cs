using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class StorageContentService(
    KitchenDbContext db, IProductCatalog catalog, IStockService stock, IStorageLocationService locations, IKitchenRunner runner)
    : IStorageContentService
{
    public async Task<bool> ChangeAsync(Guid stationId, Guid productId, decimal amount, bool? isFrozen = null, CancellationToken ct = default)
    {
        if (await FindForChangeAsync(stationId, ct) is not { } storage)
            return false;
        // Herausnehmen geht immer, auch wenn es das Produkt nicht mehr gibt.
        if (amount != 0 && await catalog.GetByIdAsync(productId, ct) is null)
            throw new ArgumentException(T($"Unbekanntes Produkt {productId}."));

        storage.Store(productId, amount, isFrozen);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> CopyStockAsync(Guid stationId, Guid storageLocationId, CancellationToken ct = default)
    {
        if (await FindForChangeAsync(stationId, ct) is not { } storage)
            return false;
        if (await locations.GetByIdAsync(storageLocationId, ct) is not { } location)
            throw new ArgumentException(T("Diesen Lagerort gibt es nicht."));

        // Zum Lagerort gehört auch Klopapier. In die Küche kommt nur Essbares.
        var foods = (await catalog.GetAllAsync(foodOnly: true, ct: ct)).Select(p => p.Id).ToHashSet();
        var entries = await stock.GetAllAsync(locationId: storageLocationId, ct: ct);
        foreach (var product in entries.Where(e => foods.Contains(e.ProductId)).GroupBy(e => e.ProductId))
            storage.Store(product.Key, product.Sum(e => e.Amount), isFrozen: location.Kind == StorageKind.Freezer);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task TakeAsync(Guid stationId, Guid productId, decimal amount, CancellationToken ct = default)
    {
        if (await FindAsync(stationId, ct) is not { } storage)
            return;
        storage.Store(productId, Math.Max(0, storage.AmountOf(productId) - amount));
        await db.SaveChangesAsync(ct);
    }

    private async Task<Station?> FindForChangeAsync(Guid id, CancellationToken ct)
    {
        if (runner.IsActive)
            throw new ConflictException(T("Während gekocht wird, lässt sich die Küche nicht umbauen."));
        var station = await FindAsync(id, ct);
        if (station is not null && !station.Kind.IsStorage())
            throw new ConflictException(T($"In '{station.Name}' lässt sich nichts lagern."));
        return station;
    }

    private Task<Station?> FindAsync(Guid id, CancellationToken ct) =>
        db.Stations.Include(s => s.Contents).FirstOrDefaultAsync(s => s.Id == id, ct);
}
