using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class RecipeEndpoints
{
    private const string GetRecipeById = nameof(GetRecipeById);

    public static IEndpointRouteBuilder MapRecipeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/kitchen/recipes").WithTags("Kitchen: Recipes");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetRecipeById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<RecipeSummaryDto>>> GetAll(IRecipeService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetAllAsync(ct));

    private static async Task<Results<Ok<RecipeDto>, NotFound>> GetById(
        Guid id, IRecipeService service, CancellationToken ct) =>
        await service.GetByIdAsync(id, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<RecipeDto>> Create(
        CreateRecipeRequest request, IRecipeService service, CancellationToken ct)
    {
        var recipe = await service.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(recipe, GetRecipeById, new { id = recipe.Id });
    }

    private static async Task<Results<Ok<RecipeDto>, NotFound>> Update(
        Guid id, UpdateRecipeRequest request, IRecipeService service, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IRecipeService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
