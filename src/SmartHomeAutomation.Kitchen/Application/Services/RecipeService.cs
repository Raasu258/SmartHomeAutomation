using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.Localization;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Kitchen sieht vom Inventory-Modul nur das öffentliche IProductCatalog, nie dessen DbContext oder Entities.
internal sealed class RecipeService(KitchenDbContext db, IProductCatalog catalog) : IRecipeService
{
    public async Task<RecipeDto> CreateAsync(CreateRecipeRequest request, CancellationToken ct = default)
    {
        var products = await LoadValidFoodProductsAsync(request.Ingredients, alreadyUsed: new HashSet<Guid>(), ct);

        var recipe = new Recipe(request.Name, request.Creator, request.Servings, request.Description);
        var ingredients = AddIngredients(recipe, request.Ingredients);
        AddSteps(recipe, request.Steps, ingredients);

        db.Recipes.Add(recipe);
        await db.SaveChangesAsync(ct);

        return recipe.ToDto(products);
    }

    public async Task<RecipeDto?> GetByIdAsync(Guid id, bool original = false, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.WithDetails().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (recipe is null)
            return null;

        var products = await catalog.GetByIdsAsync(recipe.Ingredients.Select(i => i.ProductId), ct);
        return recipe.ToDto(products, original);
    }

    public async Task<IReadOnlyList<RecipeSummaryDto>> GetAllAsync(CancellationToken ct = default)
    {
        // Projektion: holt nur die benötigten Spalten statt kompletter Entities.
        var rows = await db.Recipes
            .AsNoTracking()
            .Select(r => new { r.Id, r.Name, r.Translations, r.Servings, r.ImageId, HasMachineRecipe = r.MachineRecipe != null, Durations = r.CookingSteps.Select(s => s.Duration).ToList() })
            .ToListAsync(ct);

        return rows
            .Select(r => new RecipeSummaryDto(
                r.Id,
                r.Translations?.Find(Languages.Current, r.Name) ?? r.Name,
                r.Servings,
                r.Durations.Aggregate(TimeSpan.Zero, (a, b) => a + b),
                r.ImageId,
                Languages.All.Select(l => r.Translations?.Find(l.Code, r.Name)).OfType<string>().Prepend(r.Name).Distinct().ToList(),
                r.HasMachineRecipe))
            // Hier sortieren statt in der Datenbank: Nach welchem Namen, hängt von der Sprache des Nutzers ab.
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeRequest request, CancellationToken ct = default)
    {
        var recipe = await db.Recipes.WithDetails().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (recipe is null)
            return null;

        // Archivierte Produkte, die schon im Rezept stecken, dürfen bleiben. Neu hinzufügen darf man sie nicht.
        var alreadyUsed = recipe.Ingredients.Select(i => i.ProductId).ToHashSet();
        var products = await LoadValidFoodProductsAsync(request.Ingredients, alreadyUsed, ct);

        var before = DescribeCooking(recipe);
        recipe.Rename(request.Name);
        recipe.ChangeDescription(request.Description);
        recipe.ChangeServings(request.Servings);

        // Komplett ersetzen: EF löscht die entfernten Kinder (Orphans) und fügt die neuen ein.
        recipe.ClearSteps();
        recipe.ClearIngredients();
        var ingredients = AddIngredients(recipe, request.Ingredients);
        AddSteps(recipe, request.Steps, ingredients);
        if (DescribeCooking(recipe) != before)
            recipe.StartNewRevision();
        recipe.MakeOwn();

        await db.SaveChangesAsync(ct);

        return recipe.ToDto(products);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        // Die DB würde das per FK (Restrict) auch verhindern, aber mit einer unlesbaren DbUpdateException.
        if (await db.Jobs.AnyAsync(j => j.Items.Any(i => i.RecipeId == id), ct))
            throw new ConflictException(T($"Recipe {id} wird noch in mindestens einem Job verwendet."));

        var imageId = await db.Recipes.Where(r => r.Id == id).Select(r => r.ImageId).FirstOrDefaultAsync(ct);

        // Direktes DELETE ohne vorheriges Laden. Zutaten und Schritte löscht Postgres per ON DELETE CASCADE.
        // Das Bild nicht: Der FK zeigt vom Rezept aufs Bild, nicht umgekehrt. Deshalb selbst löschen, in derselben Transaktion.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var deleted = await db.Recipes.Where(r => r.Id == id).ExecuteDeleteAsync(ct);
        if (imageId is { } image)
            await db.Images.Where(i => i.Id == image).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);

        return deleted > 0;
    }

    public async Task<RecipeTranslationsDto?> GetTranslationsAsync(Guid id, CancellationToken ct = default) =>
        await db.Recipes.WithDetails().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct) is { } recipe
            ? new RecipeTranslationsDto(recipe.Texts(), recipe.CurrentTranslations())
            : null;

    public async Task<bool> SaveTranslationsAsync(Guid id, SaveRecipeTranslationsRequest request, CancellationToken ct = default)
    {
        if (await db.Recipes.WithDetails().FirstOrDefaultAsync(r => r.Id == id, ct) is not { } recipe)
            return false;

        recipe.ChangeTranslations(request.Translations);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Alles, was fürs Kochen zählt, als ein Text zum Vergleichen. Wer nur den Namen oder das Bild ändert, muss das
    // Maschinenrezept nicht neu prüfen. (Mit Format, weil 200 aus der Datenbank als 200,000 zurückkommt.)
    internal static string DescribeCooking(Recipe recipe)
    {
        var ingredients = recipe.Ingredients.ToDictionary(i => i.Id, i => $"{i.ProductId} {i.Amount:0.###} {i.Unit}");
        var steps = recipe.CookingSteps.OrderBy(s => s.Order).Select(s =>
            $"{s.Name}|{s.Description}|{s.Duration}|{Join(s.UsedIngredients.Select(u => $"{u.Amount:0.###} von {ingredients[u.IngredientId]}"))}");
        return $"{recipe.Servings}\n{Join(ingredients.Values)}\n{string.Join("\n", steps)}";

        // Sortiert, weil die Datenbank bei Zutaten keine Reihenfolge verspricht.
        static string Join(IEnumerable<string> texts) => string.Join(", ", texts.Order(StringComparer.Ordinal));
    }

    // Jede Zutat muss auf ein existierendes, nicht archiviertes Lebensmittel zeigen
    // (Ausnahme: es steckt schon im Rezept), und ihre Einheit muss sich in die des Produkts umrechnen lassen.
    // Liefert die Produkte gleich fürs DTO mit.
    private async Task<IReadOnlyDictionary<Guid, ProductDto>> LoadValidFoodProductsAsync(
        IReadOnlyList<IngredientInput> ingredients,
        IReadOnlySet<Guid> alreadyUsed,
        CancellationToken ct)
    {
        var products = await catalog.GetByIdsAsync(ingredients.Select(i => i.ProductId), ct);

        var errors = new List<string>();
        foreach (var productId in ingredients.Select(i => i.ProductId).Distinct())
        {
            if (!products.TryGetValue(productId, out var product))
                errors.Add(T($"Produkt {productId} existiert nicht."));
            else if (product.Food is null)
                errors.Add(T($"'{product.Name}' ist kein Lebensmittel."));
            else if (product.IsArchived && !alreadyUsed.Contains(productId))
                errors.Add(T($"'{product.Name}' ist archiviert."));
        }

        // Ohne Umrechnung kann später weder der Bestand abgezogen noch eine Einkaufsliste berechnet werden.
        // Ausnahme Prise: Schätzmenge, die beim Verbrauchen ignoriert wird.
        foreach (var input in ingredients)
        {
            if (products.TryGetValue(input.ProductId, out var product)
                && !input.Unit.IsEstimate()
                && !input.Unit.CanConvertTo(product.DefaultUnit))
            {
                errors.Add(T($"'{product.Name}' wird in {product.DefaultUnit} geführt, {input.Unit} lässt sich nicht umrechnen."));
            }
        }

        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors));

        return products;
    }

    private static List<Ingredient> AddIngredients(Recipe recipe, IReadOnlyList<IngredientInput> ingredients) =>
        ingredients
            .Select(input => recipe.AddIngredient(input.ProductId, input.Amount, input.Unit, input.Note))
            .ToList();

    // Übersetzt die Listen-Positionen aus dem Request in die Ids der gerade angelegten Zutaten.
    private static void AddSteps(Recipe recipe, IReadOnlyList<CookingStepInput> steps, List<Ingredient> ingredients)
    {
        foreach (var input in steps)
        {
            var used = (input.UsedIngredients ?? [])
                .Select(u =>
                {
                    if (u.IngredientIndex < 0 || u.IngredientIndex >= ingredients.Count)
                        throw new ArgumentException(
                            T($"Schritt '{input.Name}': IngredientIndex {u.IngredientIndex} existiert nicht."));
                    return (ingredients[u.IngredientIndex].Id, u.Amount);
                });

            recipe.AddStep(input.Name, input.Description, input.Duration, used);
        }
    }
}
