using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.UI.Api;

public sealed class RecipesApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/kitchen/recipes";

    public Task<IReadOnlyList<RecipeSummaryDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<RecipeSummaryDto>>(Base, ct);

    // original: zum Bearbeiten. Sonst kommen die Texte übersetzt, und Speichern würde das Original damit überschreiben.
    public Task<RecipeDto?> GetByIdAsync(Guid id, bool original = false, CancellationToken ct = default) =>
        FindAsync<RecipeDto>($"{Base}/{id}?original={original}", ct);

    public Task<RecipeTranslationsDto?> GetTranslationsAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<RecipeTranslationsDto>($"{Base}/{id}/translations", ct);

    public Task SaveTranslationsAsync(Guid id, SaveRecipeTranslationsRequest request, CancellationToken ct = default) =>
        PutAsync($"{Base}/{id}/translations", request, ct);

    public Task<RecipeDto> CreateAsync(CreateRecipeRequest request, CancellationToken ct = default) =>
        PostAsync<RecipeDto>(Base, request, ct);

    public Task<RecipeDto> UpdateAsync(Guid id, UpdateRecipeRequest request, CancellationToken ct = default) =>
        PutAsync<RecipeDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);

    // Rezepte, die bald Ablaufendes verwerten. Beste zuerst.
    public Task<IReadOnlyList<UseUpSuggestionDto>> GetUseUpAsync(int days, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<UseUpSuggestionDto>>($"{Base}/use-up?days={days}", ct);

    // Reicht der freie Bestand für dieses Rezept?
    public Task<IReadOnlyList<IngredientAvailabilityDto>> GetAvailabilityAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<IngredientAvailabilityDto>>($"{Base}/{id}/availability", ct);

    public Task<IReadOnlyList<MachineStepInput>> GetMachineDraftAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<MachineStepInput>>($"{Base}/{id}/machine/draft", ct);

    public Task<RecipeDto> SaveMachineRecipeAsync(Guid id, SaveMachineRecipeRequest request, CancellationToken ct = default) =>
        PutAsync<RecipeDto>($"{Base}/{id}/machine", request, ct);

    public Task DeleteMachineRecipeAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}/machine", ct);

    // Nach dem Speichern aufrufen. Ohne Änderung kein Request.
    public async Task<RecipeDto> ApplyImageAsync(RecipeDto recipe, ImageChange? change, CancellationToken ct = default) => change switch
    {
        null => recipe,
        { IsRemove: true } => await DeleteAsync<RecipeDto>($"{Base}/{recipe.Id}/image", ct),
        _ => await PutFileAsync<RecipeDto>($"{Base}/{recipe.Id}/image", change.Data, change.ContentType, "image", ct),
    };
}
