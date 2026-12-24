using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application.Contracts;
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
        var needs = ingredients.ToList();
        var productIds = needs.Select(n => n.ProductId).Distinct().ToList();
        return StockComparison.Compare(
            needs, await catalog.GetByIdsAsync(productIds, ct), await stock.GetFreeAmountsAsync(productIds, ct));
    }
}
