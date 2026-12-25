using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class MachineRecipeService(KitchenDbContext db, IProductCatalog catalog) : IMachineRecipeService
{
    public async Task<IReadOnlyList<MachineStepInput>?> GetDraftAsync(Guid recipeId, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.WithDetails().AsNoTracking().FirstOrDefaultAsync(r => r.Id == recipeId, ct);
        if (recipe is null)
            return null;

        var products = await catalog.GetByIdsAsync(recipe.Ingredients.Select(i => i.ProductId), ct);
        return MachineRecipeDraft.Create(recipe, products);
    }

    public async Task<RecipeDto?> SaveAsync(Guid recipeId, SaveMachineRecipeRequest request, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.WithDetails().FirstOrDefaultAsync(r => r.Id == recipeId, ct);
        if (recipe is null)
            return null;
        if (recipe.Revision != request.RecipeRevision)
            throw new ConflictException(T("Das Rezept wurde inzwischen geändert. Bitte neu laden und noch einmal prüfen."));

        // Dass jedes Produkt eine Zutat des Rezepts ist, prüft die Entity. Dann gibt es das Produkt auch.
        recipe.ChangeMachineRecipe(request.Steps);
        recipe.MakeOwn();
        await db.SaveChangesAsync(ct);

        return recipe.ToDto(await catalog.GetByIdsAsync(recipe.Ingredients.Select(i => i.ProductId), ct));
    }

    public async Task<bool> DeleteAsync(Guid recipeId, CancellationToken ct = default)
    {
        await db.Recipes.Where(r => r.Id == recipeId).ExecuteUpdateAsync(r => r.SetProperty(x => x.IsSample, false), ct);   // sonst käme es zurück
        return await db.MachineRecipes.Where(m => m.RecipeId == recipeId).ExecuteDeleteAsync(ct) > 0;
    }
}
