using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;

namespace SmartHomeAutomation.Api.Endpoints;

// Nur in Development gemappt (siehe Program.cs). Alle dürfen beliebig oft aufgerufen werden.
internal static class DevEndpoints
{
    public static IEndpointRouteBuilder MapDevEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dev").WithTags("Dev");

        group.MapPost("/seed", Seed);
        group.MapPost("/purge-products", PurgeProducts);

        return app;
    }

    // Products: Anzahl der Einträge aus products.json (neu angelegt oder schon vorhanden).
    private sealed record SeedResult(int Products, int RecipesCreated);

    private sealed record PurgeResult(int ProductsDeleted);

    // Die API ist die einzige Stelle, die beide Module kennt, deshalb passiert die Verknüpfung hier.
    // Legt nichts doppelt an.
    private static async Task<Ok<SeedResult>> Seed(
        IProductSeeder productSeeder, IRecipeSeeder recipeSeeder, CancellationToken ct)
    {
        // Reihenfolge ist Pflicht: Die Rezepte brauchen die Guids der Produkte.
        var productIds = await productSeeder.SeedAsync(ct);
        var recipesCreated = await recipeSeeder.SeedAsync(productIds, ct: ct);

        return TypedResults.Ok(new SeedResult(productIds.Count, recipesCreated));
    }

    // Dasselbe, was der ProductPurgeWorker stündlich macht, nur sofort. Zum Testen, ohne eine Stunde zu warten.
    private static async Task<Ok<PurgeResult>> PurgeProducts(IProductCatalog catalog, CancellationToken ct) =>
        TypedResults.Ok(new PurgeResult(await catalog.PurgePendingDeletionsAsync(ct)));
}
