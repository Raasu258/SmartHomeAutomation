using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Data.Seed;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.Localization;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Spielt recipes.json ein. Kennt Inventory nur über die übergebene key → Guid-Map, nicht über IProductCatalog:
// Die Produkte hat der ProductSeeder gerade selbst angelegt, eine zweite Prüfung brächte nichts.
internal sealed class RecipeSeeder(KitchenDbContext db) : IRecipeSeeder
{
    private const string ResourceName = "SmartHomeAutomation.Kitchen.Data.Seed.recipes.json";

    // Deutscher Text → Übersetzung, für alle Rezepte zusammen. Mit Bindestrich: "recipes.en.json" hielte der Build für eine
    // Sprachdatei von .NET und legte sie in eine eigene DLL.
    private static string TranslationsOf(string language) => $"SmartHomeAutomation.Kitchen.Data.Seed.recipes-{language}.json";

    public async Task<int> SeedAsync(IReadOnlyDictionary<string, Guid> productIds, bool createMissing = true, CancellationToken ct = default)
    {
        var entries = await EmbeddedJson.ReadAsync<List<RecipeSeedEntry>>(typeof(RecipeSeeder).Assembly, ResourceName, ct);

        var translations = await ReadTranslationsAsync(ct);

        var created = 0;
        foreach (var entry in entries)
        {
            // Idempotent: Rezepte haben keinen eindeutigen Namen, deshalb Name + Creator ("Seed") als Erkennungszeichen.
            var recipes = await db.Recipes.WithDetails().Where(r => r.Name == entry.Name && r.Creator == entry.Creator).ToListAsync(ct);
            if (recipes.Count == 0 && createMissing)
            {
                var recipe = BuildRecipe(entry, productIds);
                recipe.MarkAsSample();
                db.Recipes.Add(recipe);
                recipes.Add(recipe);
                created++;
            }
            foreach (var recipe in recipes.Where(r => r.IsSample))
                await BringUpToDateAsync(recipe, entry, productIds, ct);

            // Auch bei Rezepten aus einem früheren Lauf, als es noch keine Übersetzungen gab.
            foreach (var recipe in recipes)
                AddMissingTranslations(recipe, translations);
        }

        await db.SaveChangesAsync(ct);
        return created;
    }

    public Task<bool> HasSamplesAsync(CancellationToken ct = default) => db.Recipes.AnyAsync(r => r.IsSample, ct);

    private async Task BringUpToDateAsync(Recipe recipe, RecipeSeedEntry entry, IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct)
    {
        if (Describe(recipe) == Describe(BuildRecipe(entry, productIds)))
            return;
        // Abgebucht wird am Ende nach dem Rezept. Das darf sich nicht ändern, während danach gekocht wird. Der nächste Start holt es nach.
        if (await db.Jobs.AnyAsync(j => j.Status == JobStatus.Running && j.Items.Any(i => i.RecipeId == recipe.Id), ct))
            return;

        recipe.ClearSteps();
        recipe.ClearIngredients();
        recipe.ChangeDescription(entry.Description);
        recipe.ChangeServings(entry.Servings);
        Fill(recipe, entry, productIds);
    }

    private static string Describe(Recipe recipe) => string.Join("\n",
        (recipe.MachineRecipe?.Steps ?? []).OrderBy(s => s.Order)
            .Select(s => $"{s.Kind} {s.RecipeStep} {s.ProductId} {s.Amount:0.###} {s.Unit} {s.TargetTemperature} {s.Seconds} {s.Power} {s.Instruction}")
            .Prepend(RecipeService.DescribeCooking(recipe)).Prepend(recipe.Description));

    public async Task<IReadOnlyList<DemoSampleDto>> GetSamplesAsync(CancellationToken ct = default)
    {
        var entries = await EmbeddedJson.ReadAsync<List<RecipeSeedEntry>>(typeof(RecipeSeeder).Assembly, ResourceName, ct);
        var texts = (await ReadTranslationsAsync(ct)).GetValueOrDefault(Languages.Current);
        return entries.Where(e => e.MachineSteps is not null)
            .Select(e => new DemoSampleDto(e.Name, texts?.GetValueOrDefault(e.Name) ?? e.Name))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Beispielrezepte nur zum Anschauen (Demo der Küche). Kommen nicht in die Datenbank.
    internal static async Task<IReadOnlyList<Recipe>> BuildAsync(
        IReadOnlyCollection<string> names, IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct)
    {
        var entries = await EmbeddedJson.ReadAsync<List<RecipeSeedEntry>>(typeof(RecipeSeeder).Assembly, ResourceName, ct);
        var translations = await ReadTranslationsAsync(ct);
        var recipes = entries.Where(e => names.Contains(e.Name)).Select(e => BuildRecipe(e, productIds)).ToList();
        foreach (var recipe in recipes)
            AddMissingTranslations(recipe, translations);
        return recipes;
    }

    // Neue Sprache: recipes-<code>.json daneben legen. Ohne Datei bleiben die Rezepte in dieser Sprache deutsch.
    private static async Task<Dictionary<string, Dictionary<string, string>>> ReadTranslationsAsync(CancellationToken ct)
    {
        var assembly = typeof(RecipeSeeder).Assembly;
        var translations = new Dictionary<string, Dictionary<string, string>>();
        foreach (var language in Languages.All.Select(l => l.Code).Where(code => assembly.GetManifestResourceInfo(TranslationsOf(code)) is not null))
            translations[language] = await EmbeddedJson.ReadAsync<Dictionary<string, string>>(assembly, TranslationsOf(language), ct);
        return translations;
    }

    // Was der Nutzer selbst übersetzt hat, bleibt. Sätze, die er im Original geändert hat, kennt die Datei nicht.
    private static void AddMissingTranslations(Recipe recipe, Dictionary<string, Dictionary<string, string>> known)
    {
        var translations = recipe.CurrentTranslations();
        var added = false;
        foreach (var (language, texts) in known)
        {
            var target = translations.TryGetValue(language, out var existing) ? existing : translations[language] = [];
            foreach (var original in recipe.Texts().Where(texts.ContainsKey))
                added |= target.TryAdd(original, texts[original]);
        }
        if (added)
            recipe.ChangeTranslations(translations);
    }

    private static Recipe BuildRecipe(RecipeSeedEntry entry, IReadOnlyDictionary<string, Guid> productIds)
    {
        var recipe = new Recipe(entry.Name, entry.Creator, entry.Servings, entry.Description);
        Fill(recipe, entry, productIds);
        return recipe;
    }

    // recipe hat noch keine Zutaten und Schritte.
    private static void Fill(Recipe recipe, RecipeSeedEntry entry, IReadOnlyDictionary<string, Guid> productIds)
    {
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
