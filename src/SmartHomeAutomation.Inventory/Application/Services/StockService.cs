using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class StockService(InventoryDbContext db) : IStockService
{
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
            ?? throw new ArgumentException($"Produkt {request.ProductId} existiert nicht.", nameof(request.ProductId));
        if (product.IsArchived)
            throw new ArgumentException($"'{product.Name}' ist archiviert und kann nicht eingelagert werden.", nameof(request.ProductId));

        if (!await db.StorageLocations.AnyAsync(l => l.Id == request.StorageLocationId, ct))
            throw new ArgumentException($"Lagerort {request.StorageLocationId} existiert nicht.", nameof(request.StorageLocationId));

        var amount = ToDefaultUnit(request.Amount, request.Unit, product.DefaultUnit);
        var entry = new StockEntry(product.Id, request.StorageLocationId, amount, request.BestBefore);

        db.StockEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        return entry.ToDto(product.DefaultUnit);
    }

    // Bestand wird immer in der DefaultUnit gespeichert (Entscheidung im inventory_stock_guide.md).
    // Diesen Helfer brauchst du in Aufgabe 4 wieder: Verbrauchen nimmt ebenfalls Menge + beliebige Einheit an.
    internal static decimal ToDefaultUnit(decimal amount, MeasuringUnit unit, MeasuringUnit defaultUnit)
    {
        if (unit.IsEstimate())
            throw new ArgumentException("Eine Prise ist nur geschätzt und zählt nicht für den Bestand.", nameof(unit));
        if (!MeasuringUnitConversion.TryConvert(amount, unit, defaultUnit, out var converted))
            throw new ArgumentException($"{unit} lässt sich nicht in {defaultUnit} (Einheit des Produkts) umrechnen.", nameof(unit));
        return converted;
    }
}
