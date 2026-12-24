using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace SmartHomeAutomation.Localization;

// Texte in der Sprache des Nutzers. Der deutsche Text steht im Code und ist zugleich der Schlüssel:
//
//   T("Speichern")                                  → en.json: "Speichern": "Save"
//   T($"'{name}' existiert bereits.")               → en.json: "'{0}' existiert bereits.": "'{0}' already exists."
//
// Fehlt eine Übersetzung, erscheint der deutsche Text. Ein Test (TranslationTests) findet solche Lücken vorher.
//
// Welche Sprache gilt, sagt CultureInfo.CurrentUICulture: in der Api pro Request (Accept-Language), im Browser pro Gerät.
// Deshalb nie in static-Feldern aufrufen, die der Server für alle Nutzer teilt.
public static class Texts
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> ByLanguage = new();

    // Auch für Texte, die erst zur Laufzeit feststehen, z. B. die Störungsmeldung eines Geräts.
    public static string T(string german) => Find(german) ?? german;

    // Für $"…{wert}…". Der Compiler übergibt Text und Werte getrennt, siehe TextTemplate.
    public static string T(TextTemplate template) =>
        string.Format(CultureInfo.CurrentCulture, Find(template.Key) ?? template.Key, template.Values);

    // Markiert einen Text, der übersetzt werden muss, aber erst woanders: Der Simulator meldet Störungen auf Deutsch,
    // und die Api übersetzt sie für jeden Nutzer einzeln.
    public static string Mark(string german) => german;

    public static IReadOnlyDictionary<string, string> Load(string language) =>
        ByLanguage.GetOrAdd(language, static code =>
        {
            // Für Deutsch gibt es keine Datei: Der Schlüssel ist schon der Text.
            using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"{code}.json");
            return stream is null ? new Dictionary<string, string>() : JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        });

    private static string? Find(string key) =>
        Load(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName).GetValueOrDefault(key);
}
