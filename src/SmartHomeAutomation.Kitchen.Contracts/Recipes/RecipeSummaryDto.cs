namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Name: in der Sprache des Nutzers. AllNames: Original und alle Übersetzungen, für die Suche.
public sealed record RecipeSummaryDto(
    Guid Id, string Name, int Servings, TimeSpan CookingTime, Guid? ImageId, IReadOnlyList<string> AllNames, bool HasMachineRecipe)
{
    public bool IsCalled(string text) => AllNames.Any(name => name.Contains(text, StringComparison.OrdinalIgnoreCase));
}
