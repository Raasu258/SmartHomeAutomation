using SmartHomeAutomation.Localization;

namespace SmartHomeAutomation.SharedKernel;

// Wie EnumGuard, für Sprachen: Übersetzungen, die Nutzer eintragen, gibt es nur für die Sprachen der App.
public static class LanguageGuard
{
    public static void ThrowIfUnknown(string code)
    {
        if (Languages.All.All(l => l.Code != code))
            throw new ArgumentException(T($"Die Sprache '{code}' gibt es nicht. Möglich: {string.Join(", ", Languages.All.Select(l => l.Code))}."));
    }
}
