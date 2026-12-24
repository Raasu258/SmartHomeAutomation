using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Das Maschinenrezept zu einem Rezept. Gelesen wird es mit dem Rezept zusammen (IRecipeService, RecipeDto.MachineRecipe).
// null / false = das Rezept (oder beim Löschen das Maschinenrezept) gibt es nicht.
public interface IMachineRecipeService
{
    // Vorschlag aus dem Text des Rezepts. Speichert nichts und kann Lücken haben.
    Task<IReadOnlyList<MachineStepInput>?> GetDraftAsync(Guid recipeId, CancellationToken ct = default);

    // Legt es an oder ersetzt es.
    Task<RecipeDto?> SaveAsync(Guid recipeId, SaveMachineRecipeRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid recipeId, CancellationToken ct = default);
}
