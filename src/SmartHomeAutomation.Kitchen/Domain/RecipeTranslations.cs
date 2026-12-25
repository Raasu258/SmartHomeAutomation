using System.Text.Json;

namespace SmartHomeAutomation.Kitchen.Domain;

// Alle übersetzten Texte eines Rezepts: Sprache → Originaltext → Übersetzung. Liegt als JSON in einer Spalte des Rezepts.
//
// Der Originaltext ist der Schlüssel, wie bei den Texten der Oberfläche. Eine Id ginge nicht: Beim Bearbeiten eines Rezepts werden seine Schritte
// neu angelegt, und alle Übersetzungen wären weg. So verliert nur der Satz seine Übersetzung, der wirklich geändert wurde.
//
// Unveränderlich: Zum Ändern eine neue anlegen (Recipe.ChangeTranslations). Daran merkt auch EF, dass es speichern muss.
internal sealed class RecipeTranslations(IReadOnlyDictionary<string, Dictionary<string, string>> texts)
{
    public IReadOnlyDictionary<string, Dictionary<string, string>> Texts => texts;

    public string? Find(string language, string original) => texts.GetValueOrDefault(language)?.GetValueOrDefault(original);

    public string ToJson() => JsonSerializer.Serialize(texts);

    public static RecipeTranslations FromJson(string json) =>
        new(JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json)!);
}
