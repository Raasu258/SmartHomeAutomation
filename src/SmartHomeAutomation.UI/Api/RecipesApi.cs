using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.UI.Api;

public sealed class RecipesApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/kitchen/recipes";

    public Task<IReadOnlyList<RecipeSummaryDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<RecipeSummaryDto>>(Base, ct);

    public Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<RecipeDto>($"{Base}/{id}", ct);

    public Task<RecipeDto> CreateAsync(CreateRecipeRequest request, CancellationToken ct = default) =>
        PostAsync<RecipeDto>(Base, request, ct);

    public Task<RecipeDto> UpdateAsync(Guid id, UpdateRecipeRequest request, CancellationToken ct = default) =>
        PutAsync<RecipeDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
