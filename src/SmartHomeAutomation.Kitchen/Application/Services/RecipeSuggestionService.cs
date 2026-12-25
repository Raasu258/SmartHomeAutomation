using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Data;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class RecipeSuggestionService(KitchenDbContext db, IProductCatalog catalog, IStockService stock) : IRecipeSuggestionService
{
    private const int MaxDays = 365;

    public async Task<IReadOnlyList<UseUpSuggestionDto>> GetUseUpAsync(int days, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, MaxDays);

        var limit = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days);
        var expiring = (await stock.GetAllAsync(ct: ct))
            .Where(e => e.BestBefore <= limit)
            .GroupBy(e => e.ProductId)
            .ToDictionary(g => g.Key, g => g.Min(e => e.BestBefore!.Value));
        if (expiring.Count == 0)
            return [];

        var recipes = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients)
            .Where(r => r.Ingredients.Any(i => expiring.Keys.Contains(i.ProductId)))
            .ToListAsync(ct);

        // Einmal für alle Rezepte zusammen laden statt pro Rezept.
        var productIds = recipes.SelectMany(r => r.Ingredients).Select(i => i.ProductId).Distinct().ToList();
        var products = await catalog.GetByIdsAsync(productIds, ct);
        var free = await stock.GetFreeAmountsAsync(productIds, ct);

        return recipes
            .Select(recipe => new UseUpSuggestionDto(
                recipe.Id,
                recipe.DisplayName,
                recipe.ImageId,
                // Eine Prise verwertet nichts. Und was laufende Jobs schon ganz reserviert haben, ist nicht mehr zu retten.
                recipe.Ingredients
                    .Where(i => !i.Unit.IsEstimate() && expiring.ContainsKey(i.ProductId) && free[i.ProductId] > 0)
                    .Select(i => i.ProductId).Distinct()
                    .Select(id => new ExpiringProductDto(id, products[id].Name, expiring[id]))
                    .OrderBy(p => p.BestBefore)
                    .ToList(),
                StockComparison.Compare(recipe.IngredientsFor(recipe.Servings), products, free).Count(i => !i.IsEnough)))
            .Where(s => s.UsesUp.Count > 0)
            .OrderByDescending(s => s.UsesUp.Count)
            .ThenBy(s => s.MissingIngredients)
            .ThenBy(s => s.UsesUp[0].BestBefore)
            .ThenBy(s => s.RecipeName)
            .ToList();
    }
}
