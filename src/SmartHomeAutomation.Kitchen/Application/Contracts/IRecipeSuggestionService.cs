using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeSuggestionService
{
    // "Was koche ich, damit nichts schlecht wird?" Rezepte mit Lebensmitteln, die in den nächsten days Tagen ablaufen
    // oder schon abgelaufen sind. Beste zuerst: verwertet am meisten, dann am wenigsten einzukaufen.
    Task<IReadOnlyList<UseUpSuggestionDto>> GetUseUpAsync(int days, CancellationToken ct = default);
}
