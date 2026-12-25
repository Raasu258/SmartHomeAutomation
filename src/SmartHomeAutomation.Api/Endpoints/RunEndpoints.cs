using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Api.Endpoints;

// Einen Job auf den Stationen kochen. Einzahl, weil es nur eine Küche gibt. Den Stand liefert GET /api/kitchen/live.
internal static class RunEndpoints
{
    public static IEndpointRouteBuilder MapRunEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/kitchen/run").WithTags("Kitchen: Kochen");

        group.MapPost("/", Start);
        group.MapGet("/demo", GetDemoSamples);
        group.MapPost("/demo", StartDemo);
        group.MapPost("/clean", Clean);
        group.MapPost("/decision", Decide);
        group.MapPost("/stop", Stop);

        return app;
    }

    private static async Task<Results<Ok<RunDto>, NotFound>> Start(StartRunRequest request, IKitchenRunner runner, CancellationToken ct) =>
        await runner.StartAsync(request.JobId, request.IsTest, ct) is { } run ? TypedResults.Ok(run) : TypedResults.NotFound();

    private static async Task<Ok<IReadOnlyList<DemoSampleDto>>> GetDemoSamples(IRecipeSeeder recipes, CancellationToken ct) =>
        TypedResults.Ok(await recipes.GetSamplesAsync(ct));

    // Die Beispielrezepte brauchen die Beispielprodukte. Fehlen sie, werden sie angelegt, wie bei der Standardküche.
    private static async Task<Results<Ok<RunDto>, NotFound>> StartDemo(
        StartDemoRequest request, IKitchenRunner runner, IProductSeeder products, CancellationToken ct)
    {
        var samples = request.RecipeId is null ? await products.SeedAsync(ct) : new Dictionary<string, Guid>();
        return await runner.StartDemoAsync(request, samples, ct) is { } run ? TypedResults.Ok(run) : TypedResults.NotFound();
    }

    private static async Task<Ok<RunDto>> Clean(IKitchenRunner runner, CancellationToken ct) => TypedResults.Ok(await runner.StartCleaningAsync(ct));

    private static Ok<RunDto> Decide(RunDecisionRequest request, IKitchenRunner runner) => TypedResults.Ok(runner.Decide(request));

    // Ohne CancellationToken: Ein Not-Aus läuft zu Ende, auch wenn der Browser inzwischen zu ist.
    private static async Task<NoContent> Stop(IKitchenRunner runner)
    {
        await runner.StopAsync(CancellationToken.None);
        return TypedResults.NoContent();
    }
}
