using System.Globalization;

namespace SmartHomeAutomation.Localization;

// Name: so, wie Leute mit dieser Sprache sie nennen. Wer kein Deutsch kann, findet sonst "Englisch" nicht.
public sealed record Language(string Code, string Name);

// Neue Sprache: Zeile hier, Datei wwwroot/lang/<code>.json und Zeile in wwwroot/lang/language.js.
public static class Languages
{
    public static readonly IReadOnlyList<Language> All = [new("de", "Deutsch"), new("en", "English")];

    public static string Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    // Für alles, was der Server von sich aus tut, also ohne Nutzer mit eigener Sprache (z. B. Meldungen an Home Assistant).
    public static void SetDefault(string code)
    {
        if (All.All(l => l.Code != code))
            throw new InvalidOperationException($"Language '{code}' gibt es nicht. Möglich: {string.Join(", ", All.Select(l => l.Code))}.");

        var culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;   // der laufende Thread hat seine schon
    }
}
