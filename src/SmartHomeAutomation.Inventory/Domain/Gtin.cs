namespace SmartHomeAutomation.Inventory.Domain;

// GTIN = weltweit eindeutige Artikelnummer des Herstellers (EAN-8, UPC-A, EAN-13, GTIN-14).
// Reine Funktionen ohne Zustand, damit sie sich ohne DB testen lassen.
internal static class Gtin
{
    // Bringt einen Code in die Form, in der er gespeichert und gesucht wird.
    // UPC-A (12 Ziffern) ist ein EAN-13 mit führender 0. Manche Scanner liefern 12, manche 13 Ziffern;
    // ohne Normalisierung würde derselbe Artikel einmal gefunden und einmal nicht.
    public static string Normalize(string code)
    {
        code = code.Trim();
        return code.Length == 12 && code.All(char.IsAsciiDigit) ? "0" + code : code;
    }

    // Länge, nur Ziffern und Prüfziffer. Erwartet einen bereits normalisierten Code.
    public static bool IsValid(string code) =>
        code.Length is 8 or 13 or 14
        && code.All(char.IsAsciiDigit)
        && code[^1] - '0' == CheckDigit(code.AsSpan(0, code.Length - 1));

    // GS1 reserviert Präfixe für den internen Gebrauch (Restricted Circulation Numbers):
    // EAN-13 mit 02, 04 oder 20–29 (Laden-Etiketten, oft mit Preis/Gewicht im Code), EAN-8 mit 0 oder 2.
    // Solche Codes gelten nur innerhalb eines Ladens bzw. einer Kette.
    public static bool IsRestricted(string code) => code.Length switch
    {
        8 => code[0] is '0' or '2',
        13 => code[0] == '2' || code.StartsWith("02", StringComparison.Ordinal) || code.StartsWith("04", StringComparison.Ordinal),
        _ => false
    };

    // Modulo 10: Von rechts nach links abwechselnd mal 3 und mal 1 gewichten.
    private static int CheckDigit(ReadOnlySpan<char> digits)
    {
        var sum = 0;
        for (var i = 0; i < digits.Length; i++)
        {
            var weight = i % 2 == 0 ? 3 : 1;   // i = Abstand von rechts
            sum += (digits[digits.Length - 1 - i] - '0') * weight;
        }
        return (10 - sum % 10) % 10;
    }
}
