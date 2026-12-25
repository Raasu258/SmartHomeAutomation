using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class StockReservationService(
    InventoryDbContext db, IStockService stock, IProductCatalog catalog, IInventorySettingsService settings) : IStockReservationService
{
    public async Task ReserveAsync(Guid ownerId, IReadOnlyList<ProductAmount> needs, CancellationToken ct = default)
    {
        await using var transaction = await db.LockStockAsync(ct);

        // Direkt löschen statt über SaveChanges: Sonst könnte EF erst einfügen und dann löschen,
        // und der Unique-Index (OwnerId, ProductId) würde meckern.
        await db.StockReservations.Where(r => r.OwnerId == ownerId).ExecuteDeleteAsync(ct);

        // Wer das Lager ausgeschaltet hat, führt keinen Bestand. Kochen soll trotzdem gehen, also nichts reservieren.
        if (!(await settings.GetAsync(ct)).StorageEnabled)
        {
            await transaction.CommitAsync(ct);
            return;
        }

        var products = await LoadProductsAsync(needs.Select(n => n.ProductId), ct);
        // Eine unbekannte Id bleibt drin, damit SumPerProduct sie meldet.
        var needed = SumPerProduct(
            needs.Where(n => !n.Unit.IsEstimate() && products.GetValueOrDefault(n.ProductId) is not { IsAlwaysAvailable: true }), products);
        var free = await stock.GetFreeAmountsAsync(needed.Keys, ct);

        // Alles auflisten, was fehlt. Sonst kauft man Mehl nach und erfährt erst dann, dass auch Milch fehlt.
        var missing = needed
            .Where(n => free[n.Key] < n.Value)
            .Select(n => $"{n.Value - free[n.Key]:0.###} {products[n.Key].DefaultUnit} {products[n.Key].DisplayName}")
            .Order()
            .ToList();
        if (missing.Count > 0)
            throw new ConflictException(T($"Nicht genug freier Bestand. Es fehlen: {string.Join(", ", missing)}."));

        db.StockReservations.AddRange(needed.Select(n => new StockReservation(ownerId, n.Key, n.Value)));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<ProductAmount>> GetAsync(Guid ownerId, CancellationToken ct = default) =>
        await db.StockReservations.AsNoTracking()
            .Where(r => r.OwnerId == ownerId)
            .Join(db.Products, r => r.ProductId, p => p.Id, (r, p) => new { r, p })
            .OrderBy(x => x.p.Name)
            .Select(x => new ProductAmount(x.p.Id, x.r.Amount, x.p.DefaultUnit))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProductAmount>> GetTotalsAsync(CancellationToken ct = default) =>
        await db.StockReservations
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Amount = g.Sum(r => r.Amount) })
            .Join(db.Products, r => r.ProductId, p => p.Id, (r, p) => new ProductAmount(p.Id, r.Amount, p.DefaultUnit))
            .ToListAsync(ct);

    public Task ConsumeAsync(Guid ownerId, CancellationToken ct = default) =>
        SettleAsync(ownerId, StockMovement.Consumed, (reserved, _) => reserved, ct);

    public Task ReleaseAsync(Guid ownerId, IReadOnlyList<ProductAmount> lost, CancellationToken ct = default) =>
        SettleAsync(ownerId, StockMovement.Discarded, (reserved, products) =>
        {
            foreach (var productId in lost.Select(l => l.ProductId).Where(id => !reserved.ContainsKey(id)))
                throw new ArgumentException(T($"Produkt {productId} ist für diesen Vorgang nicht reserviert."));

            var taken = SumPerProduct(lost, products);
            foreach (var (productId, amount) in taken.Where(t => t.Value > reserved[t.Key]))
                throw new ArgumentException(T($"'{products[productId].DisplayName}': Verlust ({amount:0.###}) ist größer als die reservierte Menge ({reserved[productId]:0.###})."));
            return taken;
        }, ct);

    // Reservierungen auflösen und abbuchen, was chooseTaken bestimmt. Beides in einer Transaktion.
    // createMovement: ob das Abgebuchte im Verlauf als verbraucht oder als verloren steht.
    private async Task SettleAsync(
        Guid ownerId,
        Func<Product, decimal, Guid?, StockMovement> createMovement,
        Func<Dictionary<Guid, decimal>, Dictionary<Guid, Product>, Dictionary<Guid, decimal>> chooseTaken,
        CancellationToken ct)
    {
        await using var transaction = await db.LockStockAsync(ct);

        var reservations = await db.StockReservations.Where(r => r.OwnerId == ownerId).ToListAsync(ct);
        if (reservations.Count == 0)
            return;   // nie reserviert oder beim ersten Versuch schon abgebucht

        var products = await LoadProductsAsync(reservations.Select(r => r.ProductId), ct);
        var taken = chooseTaken(reservations.ToDictionary(r => r.ProductId, r => r.Amount), products);

        var entries = await db.StockEntries.Where(e => taken.Keys.Contains(e.ProductId)).ToListAsync(ct);
        foreach (var (productId, amount) in taken)
        {
            StockConsumption.Consume(entries.Where(e => e.ProductId == productId).ToList(), amount);
            db.StockMovements.Add(createMovement(products[productId], amount, ownerId));
        }

        db.StockEntries.RemoveRange(entries.Where(e => e.IsEmpty));
        db.StockReservations.RemoveRange(reservations);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // Vielleicht war das der letzte Rest eines zum Löschen vorgemerkten Produkts.
        if (products.Values.Any(p => p.DeletionRequestedAt is not null))
            await catalog.PurgePendingDeletionsAsync(ct);
    }

    private async Task<Dictionary<Guid, Product>> LoadProductsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.Distinct().ToList();
        return await db.Products.AsNoTracking().Where(p => wanted.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
    }

    // Rechnet alles in die DefaultUnit um und fasst gleiche Produkte zusammen (Mehl in zwei Rezepten).
    private static Dictionary<Guid, decimal> SumPerProduct(IEnumerable<ProductAmount> amounts, Dictionary<Guid, Product> products) =>
        amounts
            .GroupBy(a => a.ProductId)
            .Select(g =>
            {
                var product = products.GetValueOrDefault(g.Key)
                    ?? throw new ArgumentException(T($"Produkt {g.Key} existiert nicht."));
                if (g.FirstOrDefault(a => !a.Unit.CanConvertTo(product.DefaultUnit)) is { } wrong)
                    throw new ArgumentException(T($"'{product.DisplayName}' wird in {product.DefaultUnit} geführt, {wrong.Unit} lässt sich nicht umrechnen."));
                // Erst summieren, dann runden: Umgerechnete Portionen haben oft mehr als 3 Nachkommastellen.
                var sum = g.Sum(a => a.Amount > 0
                    ? StockService.ToDefaultUnit(a.Amount, a.Unit, product.DefaultUnit)
                    : throw new ArgumentException(T($"'{product.DisplayName}': Die Menge muss größer als 0 sein.")));
                return (product.Id, Amount: decimal.Round(sum, Quantity.Scale));
            })
            .Where(x => x.Amount > 0)
            .ToDictionary(x => x.Id, x => x.Amount);
}
