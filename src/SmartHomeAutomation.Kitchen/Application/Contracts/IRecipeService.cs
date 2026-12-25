using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeService
{
    Task<RecipeDto> CreateAsync(CreateRecipeRequest request, CancellationToken ct = default);

    // original: Texte so, wie sie eingegeben wurden, statt in der Sprache des Nutzers. Zum Bearbeiten.
    Task<RecipeDto?> GetByIdAsync(Guid id, bool original = false, CancellationToken ct = default);
    Task<IReadOnlyList<RecipeSummaryDto>> GetAllAsync(CancellationToken ct = default);
    Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    // null bzw. false = Rezept unbekannt.
    Task<RecipeTranslationsDto?> GetTranslationsAsync(Guid id, CancellationToken ct = default);
    Task<bool> SaveTranslationsAsync(Guid id, SaveRecipeTranslationsRequest request, CancellationToken ct = default);
}
