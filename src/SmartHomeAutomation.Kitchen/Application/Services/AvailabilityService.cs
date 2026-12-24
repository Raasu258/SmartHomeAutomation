using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Data;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class AvailabilityService(KitchenDbContext db, IProductCatalog catalog, IStockService stock) : IAvailabilityService
{
    public async Task<IReadOnlyList<IngredientAvailabilityDto>?> GetForRecipeAsync(Guid recipeId, int? servings = null, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.AsNoTracking().Include(r => r.Ingredients).FirstOrDefaultAsync(r => r.Id == recipeId, ct);
        return recipe is null ? null : await CompareWithStockAsync(recipe.IngredientsFor(servings ?? recipe.Servings), ct);
    }

    public async Task<IReadOnlyList<IngredientAvailabilityDto>?> GetForJobAsync(Guid jobId, CancellationToken ct = default)
    {
        var job = await db.Jobs.AsNoTracking()
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.Ingredients)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);
        return job is null ? null : await CompareWithStockAsync(job.RequiredIngredients(), ct);
    }

    private async Task<IReadOnlyList<IngredientAvailabilityDto>> CompareWithStockAsync(IEnumerable<ProductAmount> ingredients, CancellationToken ct)
    {
        var all = ingredients.ToList();
        var products = await catalog.GetByIdsAsync(all.Select(i => i.ProductId), ct);
        var needed = all
            .Where(i => !i.Unit.IsEstimate() && products.GetValueOrDefault(i.ProductId) is not { IsAlwaysAvailable: true })
            .ToList();
        var free = await stock.GetFreeAmountsAsync(needed.Select(i => i.ProductId), ct);

        return needed
            .GroupBy(i => i.ProductId)
            .Select(g =>
            {
                // Anzeige in der Einheit des Produkts, darin steht auch der Bestand.
                if (products.TryGetValue(g.Key, out var product) && g.All(i => i.Unit.CanConvertTo(product.DefaultUnit)))
                    return new IngredientAvailabilityDto(g.Key, product.Name, Sum(g, product.DefaultUnit), free[g.Key], product.DefaultUnit);

                // Produkt gelöscht oder auf eine unpassende Einheit umgestellt (g → Stück): lässt sich nicht vergleichen.
                var first = g.First();
                return new IngredientAvailabilityDto(g.Key, product?.Name ?? RecipeMappings.UnknownProductName, first.Amount, 0, first.Unit);
            })
            .OrderBy(i => i.ProductName)
            .ToList();
    }

    private static decimal Sum(IEnumerable<ProductAmount> amounts, MeasuringUnit unit) =>
        decimal.Round(amounts.Sum(a => MeasuringUnitConversion.TryConvert(a.Amount, a.Unit, unit, out var converted) ? converted : 0), 3);
}
