using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class StockService(InventoryDbContext db, IProductCatalog catalog) : IStockService
{
    private const int MaxMovements = 500;

    public async Task<IReadOnlyList<StockEntryDto>> GetAllAsync(Guid? productId = null, Guid? locationId = null, CancellationToken ct = default)
    {
        IQueryable<StockEntry> entries = db.StockEntries.AsNoTracking();
        if (productId is { } pid)
            entries = entries.Where(e => e.ProductId == pid);
        if (locationId is { } lid)
            entries = entries.Where(e => e.StorageLocationId == lid);

        // Join statt zweiter Abfrage: Die Einheit steht am Produkt.
        // Sortierung wie beim Verbrauchen: früheres MHD zuerst, ohne MHD zuletzt, bei Gleichstand die ältere Charge.
        var rows = await entries
            .Join(db.Products, e => e.ProductId, p => p.Id, (e, p) => new { Entry = e, p.DefaultUnit })
            .OrderBy(r => r.Entry.BestBefore == null)
            .ThenBy(r => r.Entry.BestBefore)
            .ThenBy(r => r.Entry.StockedAt)
            .ToListAsync(ct);

        return rows.Select(r => r.Entry.ToDto(r.DefaultUnit)).ToList();
    }

    public async Task<StockEntryDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.StockEntries.AsNoTracking()
            .Where(e => e.Id == id)
            .Join(db.Products, e => e.ProductId, p => p.Id, (e, p) => new { Entry = e, p.DefaultUnit })
            .FirstOrDefaultAsync(ct);
        return row?.Entry.ToDto(row.DefaultUnit);
    }

    // Produkt und Lagerort stehen im Body. Fehlen sie, ist das eine ungültige Eingabe (400), kein "nicht gefunden" (404).
    public async Task<StockEntryDto> AddAsync(AddToStockRequest request, CancellationToken ct = default)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ProductId, ct)
            ?? throw new ArgumentException(T($"Produkt {request.ProductId} existiert nicht."), nameof(request.ProductId));
        if (product.IsArchived)
            throw new ArgumentException(T($"'{product.DisplayName}' ist archiviert und kann nicht eingelagert werden."), nameof(request.ProductId));

        if (!await db.StorageLocations.AnyAsync(l => l.Id == request.StorageLocationId, ct))
            throw new ArgumentException(T($"Lagerort {request.StorageLocationId} existiert nicht."), nameof(request.StorageLocationId));

        var amount = ToDefaultUnit(request.Amount, request.Unit, product.DefaultUnit);
        var entry = new StockEntry(product.Id, request.StorageLocationId, amount, request.BestBefore);

        db.StockEntries.Add(entry);
        db.StockMovements.Add(StockMovement.Added(product, amount));
        await db.SaveChangesAsync(ct);
        return entry.ToDto(product.DefaultUnit);
    }

    // Archivierte und zum Löschen vorgemerkte Produkte dürfen verbraucht werden, genau dafür ist der Restbestand ja da.
    public async Task<bool> ConsumeAsync(Guid productId, ConsumeStockRequest request, CancellationToken ct = default)
    {
        await using var transaction = await db.LockStockAsync(ct);

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null)
            return false;

        var amount = ToDefaultUnit(request.Amount, request.Unit, product.DefaultUnit);
        var entries = await db.StockEntries.Where(e => e.ProductId == productId).ToListAsync(ct);

        // Wirft bei zu wenig Bestand, bevor irgendeine Charge geändert wurde. Dann wird auch nichts gespeichert.
        StockConsumption.Consume(entries, amount, await GetReservedAsync(productId, ct));
        db.StockMovements.Add(StockMovement.Consumed(product, amount));

        await SaveDecreaseAsync(product, entries, transaction, ct);
        return true;
    }

    public Task<bool> RemoveAsync(Guid id, CancellationToken ct = default) =>
        DecreaseEntryAsync(id, (entry, _) => entry.Amount, ct);

    public Task<bool> DiscardAsync(Guid id, DiscardStockRequest request, CancellationToken ct = default) =>
        DecreaseEntryAsync(id, (_, product) => ToDefaultUnit(request.Amount, request.Unit, product.DefaultUnit), ct);

    public async Task<StockEntryDto?> CorrectAsync(Guid id, CorrectStockEntryRequest request, CancellationToken ct = default)
    {
        await using var transaction = await db.LockStockAsync(ct);

        var entry = await db.StockEntries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entry is null)
            return null;

        var product = await db.Products.AsNoTracking().FirstAsync(p => p.Id == entry.ProductId, ct);
        var amount = ToDefaultUnit(request.Amount, request.Unit, product.DefaultUnit);
        if (amount < entry.Amount)
            await EnsureFreeAsync(product.Id, entry.Amount - amount, ct);

        // Wurde nur das MHD geändert, ist am Bestand nichts passiert.
        if (amount != entry.Amount)
            db.StockMovements.Add(StockMovement.Corrected(product, amount - entry.Amount));
        entry.Correct(amount, request.BestBefore);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return entry.ToDto(product.DefaultUnit);
    }

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetFreeAmountsAsync(IEnumerable<Guid> productIds, CancellationToken ct = default)
    {
        var ids = productIds.Distinct().ToList();
        var inStock = await db.StockEntries.Where(e => ids.Contains(e.ProductId))
            .GroupBy(e => e.ProductId)
            .Select(g => new { g.Key, Amount = g.Sum(e => e.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Amount, ct);
        var reserved = await db.StockReservations.Where(r => ids.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { g.Key, Amount = g.Sum(r => r.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Amount, ct);

        return ids.ToDictionary(id => id, id => inStock.GetValueOrDefault(id) - reserved.GetValueOrDefault(id));
    }

    // Gemeinsamer Ablauf für Entsorgen und Ausbuchen: Beide betreffen genau eine Charge.
    private async Task<bool> DecreaseEntryAsync(Guid id, Func<StockEntry, Product, decimal> getAmount, CancellationToken ct)
    {
        await using var transaction = await db.LockStockAsync(ct);

        var entry = await db.StockEntries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entry is null)
            return false;

        var product = await db.Products.AsNoTracking().FirstAsync(p => p.Id == entry.ProductId, ct);
        var amount = getAmount(entry, product);

        // Erst die Charge selbst (passt die Menge überhaupt?), dann die Reservierungen.
        entry.Discard(amount);
        await EnsureFreeAsync(product.Id, amount, ct);
        db.StockMovements.Add(StockMovement.Discarded(product, amount));

        await SaveDecreaseAsync(product, [entry], transaction, ct);
        return true;
    }

    private async Task SaveDecreaseAsync(Product product, IReadOnlyList<StockEntry> entries, IDbContextTransaction transaction, CancellationToken ct)
    {
        db.StockEntries.RemoveRange(entries.Where(e => e.IsEmpty));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await PurgeIfFreedAsync(product, ct);
    }

    // Fragt die Datenbank, dort steht noch der Stand vor der Änderung.
    private async Task EnsureFreeAsync(Guid productId, decimal amount, CancellationToken ct)
    {
        var available = await db.StockEntries.Where(e => e.ProductId == productId).SumAsync(e => e.Amount, ct);
        StockConsumption.EnsureFree(available, amount, await GetReservedAsync(productId, ct));
    }

    private Task<decimal> GetReservedAsync(Guid productId, CancellationToken ct) =>
        db.StockReservations.Where(r => r.ProductId == productId).SumAsync(r => r.Amount, ct);

    // Unbekanntes Ziel ist eine ungültige Eingabe im Body (→ 400), die Charge selbst gibt es ja.
    public async Task<StockEntryDto?> MoveAsync(Guid id, MoveStockEntryRequest request, CancellationToken ct = default)
    {
        var entry = await db.StockEntries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entry is null)
            return null;

        if (!await db.StorageLocations.AnyAsync(l => l.Id == request.StorageLocationId, ct))
            throw new ArgumentException(T($"Lagerort {request.StorageLocationId} existiert nicht."), nameof(request.StorageLocationId));

        entry.Move(request.StorageLocationId);
        await db.SaveChangesAsync(ct);

        var unit = await db.Products.AsNoTracking().Where(p => p.Id == entry.ProductId).Select(p => p.DefaultUnit).FirstAsync(ct);
        return entry.ToDto(unit);
    }

    public async Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(Guid? productId = null, int take = 100, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(take, MaxMovements);

        IQueryable<StockMovement> movements = db.StockMovements;
        if (productId is { } id)
            movements = movements.Where(m => m.ProductId == id);

        var latest = await movements.AsNoTracking()
            .OrderByDescending(m => m.OccurredAt)
            .Take(take)
            .ToListAsync(ct);

        var ids = latest.Select(m => m.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        return latest
            .Where(m => products.ContainsKey(m.ProductId))   // zwischen den zwei Abfragen gelöscht
            .Select(m => new StockMovementDto(
                m.Id, m.ProductId, products[m.ProductId].DisplayName, m.Kind, m.Amount, m.Unit, m.OccurredAt, m.OwnerId))
            .ToList();
    }

    // War die letzte Charge eines vorgemerkten Produkts weg, gleich löschen statt auf den stündlichen Worker zu warten.
    // Ob noch ein Rezept das Produkt nutzt, prüft der ProductCatalog. Der Worker bleibt das Sicherheitsnetz.
    private async Task PurgeIfFreedAsync(Product product, CancellationToken ct)
    {
        if (product.DeletionRequestedAt is null)
            return;
        if (await db.StockEntries.AnyAsync(e => e.ProductId == product.Id, ct))
            return;

        await catalog.PurgePendingDeletionsAsync(ct);
    }

    // Bestand wird immer in der DefaultUnit gespeichert (Entscheidung im inventory_stock_guide.md).
    // Einlagern und Verbrauchen nehmen beide Menge + beliebige umrechenbare Einheit an.
    internal static decimal ToDefaultUnit(decimal amount, MeasuringUnit unit, MeasuringUnit defaultUnit)
    {
        if (unit.IsEstimate())
            throw new ArgumentException(T("Eine Prise ist nur geschätzt und zählt nicht für den Bestand."), nameof(unit));
        if (!MeasuringUnitConversion.TryConvert(amount, unit, defaultUnit, out var converted))
            throw new ArgumentException(T($"{unit} lässt sich nicht in {defaultUnit} (Einheit des Produkts) umrechnen."), nameof(unit));
        return converted;
    }
}
