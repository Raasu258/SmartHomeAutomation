using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// "Kann ich das mit meinem Vorrat kochen?" Schätzmengen (Prise) und immer verfügbare Produkte (Leitungswasser)
// kommen in der Antwort nicht vor.
public interface IAvailabilityService
{
    // servings null = Portionen des Rezepts. Ergebnis null = Rezept unbekannt.
    Task<IReadOnlyList<IngredientAvailabilityDto>?> GetForRecipeAsync(Guid recipeId, int? servings = null, CancellationToken ct = default);

    // Alle Rezepte des Jobs zusammen. Ergebnis null = Job unbekannt.
    Task<IReadOnlyList<IngredientAvailabilityDto>?> GetForJobAsync(Guid jobId, CancellationToken ct = default);
}
