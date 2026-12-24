using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Data.Seed;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Spielt recipes.json ein. Kennt Inventory nur über die übergebene key → Guid-Map, nicht über IProductCatalog:
// Die Produkte hat der ProductSeeder gerade selbst angelegt, eine zweite Prüfung brächte nichts.
internal sealed class RecipeSeeder(KitchenDbContext db) : IRecipeSeeder
{
    private const string ResourceName = "SmartHomeAutomation.Kitchen.Data.Seed.recipes.json";

    public async Task<int> SeedAsync(IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct = default)
    {
        var entries = await EmbeddedJson.ReadAsync<List<RecipeSeedEntry>>(typeof(RecipeSeeder).Assembly, ResourceName, ct);

        var created = 0;
        foreach (var entry in entries)
        {
            // Idempotent: Rezepte haben keinen eindeutigen Namen, deshalb Name + Creator ("Seed") als Erkennungszeichen.
            if (await db.Recipes.AnyAsync(r => r.Name == entry.Name && r.Creator == entry.Creator, ct))
                continue;

            db.Recipes.Add(BuildRecipe(entry, productIds));
            created++;
        }

        await db.SaveChangesAsync(ct);
        return created;
    }

    private static Recipe BuildRecipe(RecipeSeedEntry entry, IReadOnlyDictionary<string, Guid> productIds)
    {
        var recipe = new Recipe(entry.Name, entry.Creator, entry.Servings, entry.Description);

        // Zweite Ebene: ref → Ingredient.Id. Die Id entsteht erst in AddIngredient, deshalb erst alle Zutaten,
        // dann die Schritte. Das Dictionary verlässt diese Methode nie.
        var ingredientIds = new Dictionary<string, Guid>();
        foreach (var input in entry.Ingredients)
        {
            if (!productIds.TryGetValue(input.ProductKey, out var productId))
                throw new InvalidOperationException(
                    $"Rezept '{entry.Name}': productKey '{input.ProductKey}' gibt es in products.json nicht.");

            var ingredient = recipe.AddIngredient(productId, input.Amount, input.Unit, input.Note);

            if (!ingredientIds.TryAdd(input.Ref, ingredient.Id))
                throw new InvalidOperationException($"Rezept '{entry.Name}': ref '{input.Ref}' kommt doppelt vor.");
        }

        foreach (var step in entry.Steps)
        {
            var used = step.UsedIngredients.Select(u => (ResolveRef(step.Name, u.Ref), u.Amount));
            recipe.AddStep(step.Name, step.Description, TimeSpan.FromMinutes(step.DurationMinutes), used);
        }

        if (entry.MachineSteps is { } machineSteps)
            recipe.ChangeMachineRecipe(machineSteps.Select(BuildMachineStep).ToList());

        return recipe;

        MachineStepInput BuildMachineStep(MachineStepSeedEntry step)
        {
            var ingredient = step.Ref is null ? null : recipe.Ingredients.First(i => i.Id == ResolveRef($"{step.Kind} {step.Ref}", step.Ref));
            return new MachineStepInput(step.Kind, step.Step, step.Instruction,
                ingredient?.ProductId, step.Amount, ingredient?.Unit, step.Temperature, step.Seconds, step.Power);
        }

        Guid ResolveRef(string stepName, string reference) =>
            ingredientIds.TryGetValue(reference, out var id)
                ? id
                : throw new InvalidOperationException(
                    $"Rezept '{entry.Name}', Schritt '{stepName}': ref '{reference}' ist keine Zutat dieses Rezepts.");
    }
}
