using SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeService
{
    Task<RecipeDto> CreateAsync(CreateRecipeRequest request, CancellationToken ct = default);
    Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<RecipeSummaryDto>> GetAllAsync(CancellationToken ct = default);
    Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
