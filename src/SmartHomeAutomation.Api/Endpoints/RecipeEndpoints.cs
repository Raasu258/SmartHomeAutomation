using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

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
        group.MapGet("/{id:guid}/availability", GetAvailability);
        group.MapGet("/use-up", GetUseUp);

        // Übersetzungen einzutragen ändert am Rezept selbst nichts, deshalb eigene Adressen.
        group.MapGet("/{id:guid}/translations", GetTranslations);
        group.MapPut("/{id:guid}/translations", SaveTranslations);

        // Gelesen wird das Maschinenrezept mit dem Rezept zusammen (RecipeDto.MachineRecipe).
        group.MapGet("/{id:guid}/machine/draft", GetMachineDraft);
        group.MapPut("/{id:guid}/machine", SaveMachineRecipe);
        group.MapDelete("/{id:guid}/machine", DeleteMachineRecipe);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<RecipeSummaryDto>>> GetAll(IRecipeService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetAllAsync(ct));

    private static async Task<Results<Ok<RecipeDto>, NotFound>> GetById(
        Guid id, IRecipeService service, CancellationToken ct, bool original = false) =>
        await service.GetByIdAsync(id, original, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();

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

    private static async Task<Results<Ok<RecipeTranslationsDto>, NotFound>> GetTranslations(
        Guid id, IRecipeService service, CancellationToken ct) =>
        await service.GetTranslationsAsync(id, ct) is { } translations ? TypedResults.Ok(translations) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> SaveTranslations(
        Guid id, SaveRecipeTranslationsRequest request, IRecipeService service, CancellationToken ct) =>
        await service.SaveTranslationsAsync(id, request, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Vorschlag aus dem Text des Rezepts, wird nicht gespeichert.
    private static async Task<Results<Ok<IReadOnlyList<MachineStepInput>>, NotFound>> GetMachineDraft(
        Guid id, IMachineRecipeService service, CancellationToken ct) =>
        await service.GetDraftAsync(id, ct) is { } steps ? TypedResults.Ok(steps) : TypedResults.NotFound();

    private static async Task<Results<Ok<RecipeDto>, NotFound>> SaveMachineRecipe(
        Guid id, SaveMachineRecipeRequest request, IMachineRecipeService service, CancellationToken ct) =>
        await service.SaveAsync(id, request, ct) is { } recipe ? TypedResults.Ok(recipe) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> DeleteMachineRecipe(
        Guid id, IMachineRecipeService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Rezepte, die bald Ablaufendes verwerten.
    private static async Task<Ok<IReadOnlyList<UseUpSuggestionDto>>> GetUseUp(
        IRecipeSuggestionService service, CancellationToken ct, int days = 7) =>
        TypedResults.Ok(await service.GetUseUpAsync(days, ct));

    // Reicht der freie Bestand? Ohne servings gelten die Portionen des Rezepts.
    private static async Task<Results<Ok<IReadOnlyList<IngredientAvailabilityDto>>, NotFound>> GetAvailability(
        Guid id, IAvailabilityService service, CancellationToken ct, int? servings = null) =>
        await service.GetForRecipeAsync(id, servings, ct) is { } list ? TypedResults.Ok(list) : TypedResults.NotFound();
}
