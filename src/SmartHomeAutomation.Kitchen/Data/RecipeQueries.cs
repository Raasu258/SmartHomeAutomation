using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data;

internal static class RecipeQueries
{
    // Das ganze Rezept. Getrennte Abfragen, weil ein einziger JOIN über alle Listen jede Zutat mit jedem Schritt kombiniert.
    public static IQueryable<Recipe> WithDetails(this IQueryable<Recipe> recipes) => recipes
        .Include(r => r.Ingredients)
        .Include(r => r.CookingSteps).ThenInclude(s => s.UsedIngredients)
        .Include(r => r.MachineRecipe).ThenInclude(m => m!.Steps)
        .AsSplitQuery();
}
