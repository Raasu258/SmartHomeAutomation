

using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class RecipeService(KitchenDbContext db) : IRecipeService
{
    // INSERT a recipe together with its ingredients
    public async Task<IRecipeService.RecipeDto> CreateAsync(IRecipeService.CreateRecipeRequest request, CancellationToken ct = default)
    {
        var recipe = new Recipe
        {
            Name = request.Name,
            Ingredients = request.Ingredients
                .Select(i => new Ingredient { Name = i.Name, Quantity = i.Quantity, Unit = i.Unit })
                .ToList()
        };

        db.Recipes.Add(recipe);          // queues the recipe AND its ingredients; EF fills the Ids here
        await db.SaveChangesAsync(ct);   // one transaction:
        // INSERT INTO kitchen."Recipes" ("Id", "Name") VALUES (@p0, @p1);
        // INSERT INTO kitchen."Ingredients" ("Id", "Name", "Quantity", "RecipeId", "Unit") VALUES (...), (...);

        return recipe.ToDto();
    }

    // SELECT one recipe with its ingredients, straight into DTOs
    public async Task<IRecipeService.RecipeDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await db.Recipes
            .Where(r => r.Id == id)
            .Select(r => new IRecipeService.RecipeDto(
                r.Id,
                r.Name,
                r.Ingredients
                    .OrderBy(i => i.Name)
                    .Select(i => new IRecipeService.IngredientDto(i.Id, i.Name, i.Quantity, i.Unit))
                    .ToList()))
            .FirstOrDefaultAsync(ct);
        
    }

    // SELECT a filtered, sorted list with a count per recipe
    public async Task<IReadOnlyList<IRecipeService.RecipeSummaryDto>> ListAsync(string? search, CancellationToken ct = default)
    {
        var query = db.Recipes.AsQueryable();        // nothing runs yet

        if (!string.IsNullOrWhiteSpace(search))      // add WHERE only if needed
            query = query.Where(r => EF.Functions.ILike(r.Name, $"%{search}%"));

        return await query
            .OrderBy(r => r.Name)
            .Select(r => new IRecipeService.RecipeSummaryDto(r.Id, r.Name, r.Ingredients.Count))
            .ToListAsync(ct);                        // now it runs
        // SELECT r."Id", r."Name",
        //        (SELECT count(*) FROM kitchen."Ingredients" AS i WHERE r."Id" = i."RecipeId")
        // FROM kitchen."Recipes" AS r
        // WHERE r."Name" ILIKE @search
        // ORDER BY r."Name"
    }

    // UPDATE one column: load, change, save
    public async Task<bool> RenameAsync(Guid id, string newName, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id, ct);  // tracked entity
        if (recipe is null) return false;

        recipe.Name = newName;            // EF notices the change
        await db.SaveChangesAsync(ct);
        // UPDATE kitchen."Recipes" SET "Name" = @p0 WHERE "Id" = @p1;   only the changed column
        return true;
    }

    // INSERT a child via the foreign key, without loading the parent
    public async Task<bool> AddIngredientAsync(Guid recipeId, IRecipeService.CreateIngredientRequest request, CancellationToken ct = default)
    {
        if (!await db.Recipes.AnyAsync(r => r.Id == recipeId, ct))   // SELECT EXISTS (...)
            return false;

        db.Ingredients.Add(new Ingredient
        {
            RecipeId = recipeId,          // setting the FK is enough
            Name = request.Name,
            Quantity = request.Quantity,
            Unit = request.Unit
        });
        await db.SaveChangesAsync(ct);
        return true;
    }

    // DELETE directly in SQL, no loading
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var deleted = await db.Recipes
            .Where(r => r.Id == id)
            .ExecuteDeleteAsync(ct);
        // DELETE FROM kitchen."Recipes" WHERE "Id" = @id;
        // ingredients go with it through ON DELETE CASCADE in the database
        return deleted > 0;
    }
}