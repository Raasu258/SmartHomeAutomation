using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class ShoppingListService(
    KitchenDbContext db, IProductCatalog catalog, IStockService stock, IInventorySettingsService settings) : IShoppingListService
{
    // Für Jobs, die später fällig sind, kauft man noch nicht ein. Überfällige zählen mit, bis sie jemand absagt.
    private const int PlanningDays = 14;

    // Beliebige feste Zahl, muss nur anders sein als die im StockLock.
    private const long LockKey = 7_276_002;

    public async Task<IReadOnlyList<ShoppingItemDto>> GetAsync(CancellationToken ct = default)
    {
        var products = (await catalog.GetAllAsync(includeArchived: true, ct: ct)).ToDictionary(p => p.Id);
        var shortages = await FindShortagesAsync(products, ct);

        // Zwei Handys öffnen die Liste gleichzeitig: Beide würden dieselbe fehlende Milch eintragen. Deshalb nacheinander.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockKey})", ct);

        var items = await db.ShoppingItems.ToListAsync(ct);
        SyncCalculatedItems(items, shortages);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return items.Select(i => ToDto(i, products)).OrderBy(i => i.IsDone).ThenBy(i => i.Text, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<ShoppingItemDto> AddAsync(AddShoppingItemRequest request, CancellationToken ct = default)
    {
        var item = new ShoppingItem(request.Text);
        db.ShoppingItems.Add(item);
        await db.SaveChangesAsync(ct);
        return ToDto(item, await LoadProductAsync(item, ct));
    }

    public async Task<ShoppingItemDto?> UpdateAsync(Guid id, UpdateShoppingItemRequest request, CancellationToken ct = default)
    {
        var item = await db.ShoppingItems.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null)
            return null;

        item.SetDone(request.IsDone);
        await db.SaveChangesAsync(ct);
        return ToDto(item, await LoadProductAsync(item, ct));
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var item = await db.ShoppingItems.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null)
            return false;
        if (item.IsCalculated)
        {
            var text = TextOf(item, await LoadProductAsync(item, ct));
            throw new ConflictException(T($"'{text}' fehlt noch und käme sofort zurück. Abhaken, einlagern oder den Mindestbestand ändern."));
        }

        db.ShoppingItems.Remove(item);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Vorhandene Zeilen behalten statt alles neu anzulegen, sonst wären die Häkchen weg.
    private void SyncCalculatedItems(List<ShoppingItem> items, IReadOnlyList<Shortage> shortages)
    {
        var open = shortages.ToDictionary(s => s.ProductId);

        foreach (var item in items.Where(i => i.IsCalculated).ToList())
        {
            if (open.Remove(item.ProductId!.Value, out var shortage))
            {
                item.ChangeShortage(shortage.ProductName, shortage.Amount, shortage.Unit);
                continue;
            }
            db.ShoppingItems.Remove(item);   // ist wieder genug da
            items.Remove(item);
        }

        var added = open.Values.Select(s => new ShoppingItem(s.ProductId, s.ProductName, s.Amount, s.Unit)).ToList();
        db.ShoppingItems.AddRange(added);
        items.AddRange(added);
    }

    private async Task<IReadOnlyList<Shortage>> FindShortagesAsync(IReadOnlyDictionary<Guid, ProductDto> products, CancellationToken ct)
    {
        var until = DateTime.UtcNow.AddDays(PlanningDays);
        var jobs = await db.Jobs.AsNoTracking()
            .Where(j => j.Status == JobStatus.Pending && j.DueDate <= until)
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.Ingredients)
            .ToListAsync(ct);

        // Ohne Lager weiß niemand, was da ist: Dann steht alles auf der Liste, was die Jobs brauchen.
        if (!(await settings.GetAsync(ct)).StorageEnabled)
        {
            var nothing = new Dictionary<Guid, decimal>();
            var withoutMinimum = products.ToDictionary(p => p.Key, p => p.Value with { MinimumStock = null });
            return ShoppingPlanner.FindShortages(Compare(nothing), withoutMinimum, nothing);
        }

        // "Frei" zählt Reservierungen laufender Jobs schon nicht mehr mit. Deshalb oben nur geplante Jobs.
        var free = await stock.GetFreeAmountsAsync(products.Keys, ct);
        return ShoppingPlanner.FindShortages(Compare(free), products, free);

        IReadOnlyList<IngredientAvailabilityDto> Compare(IReadOnlyDictionary<Guid, decimal> available) =>
            StockComparison.Compare(jobs.SelectMany(j => j.RequiredIngredients()), products, available);
    }

    private Task<IReadOnlyDictionary<Guid, ProductDto>> LoadProductAsync(ShoppingItem item, CancellationToken ct) =>
        catalog.GetByIdsAsync(item.ProductId is { } id ? [id] : [], ct);

    // In der Liste gespeichert ist der Originalname. Die Sprache kommt erst beim Lesen dazu, denn dieselbe Liste
    // sehen vielleicht zwei Leute in zwei Sprachen.
    private static string TextOf(ShoppingItem item, IReadOnlyDictionary<Guid, ProductDto> products) =>
        item.ProductId is { } id && products.TryGetValue(id, out var product) ? product.Name : item.Text;

    private static ShoppingItemDto ToDto(ShoppingItem item, IReadOnlyDictionary<Guid, ProductDto> products) =>
        new(item.Id, TextOf(item, products), item.ProductId, item.Amount, item.Unit, item.IsDone);
}
