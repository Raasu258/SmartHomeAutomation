namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Texts: alles, was man an diesem Rezept übersetzen kann, im Original und in der Reihenfolge des Rezepts.
// Translations: Sprache → Originaltext → Übersetzung. Was fehlt, erscheint im Original.
public sealed record RecipeTranslationsDto(
    IReadOnlyList<string> Texts,
    IReadOnlyDictionary<string, Dictionary<string, string>> Translations);

// Ersetzt alle Übersetzungen des Rezepts. Leere Texte und weggelassene Sprachen heißt: keine Übersetzung.
public sealed record SaveRecipeTranslationsRequest(IReadOnlyDictionary<string, Dictionary<string, string>> Translations);
