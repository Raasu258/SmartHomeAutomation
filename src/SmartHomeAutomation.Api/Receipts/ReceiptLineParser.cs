using System.Globalization;
using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Api.Receipts;

// Sehr einfache Heuristik für deutsche Kassenzettel: "Artikelname   2,99" je Zeile, manchmal mit einem
// MwSt-Kennbuchstaben danach ("2,99 A"). Bewusst keine Zeilen herausfiltern (keine Erkennung von
// "SUMME"/"MWST"/etc.): Lieber eine Zeile zu viel, die man im UI löscht, als ein Artikel, der lautlos fehlt.
// Wird sich an echten Kassenzetteln noch zeigen müssen, wo das Format abweicht.
internal static class ReceiptLineParser
{
    private static readonly Regex PriceAtEnd = new(
        @"^(?<desc>.+?)\s+(?<price>-?\d{1,4}[.,]\d{2})\s*[A-Za-z]?\*?$",
        RegexOptions.Compiled);

    public static IReadOnlyList<ReceiptLineSuggestionDto> Parse(string text)
    {
        var lines = new List<ReceiptLineSuggestionDto>();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            var match = PriceAtEnd.Match(line);
            if (match.Success && decimal.TryParse(
                    match.Groups["price"].Value.Replace(',', '.'),
                    NumberStyles.Number, CultureInfo.InvariantCulture, out var price))
            {
                lines.Add(new ReceiptLineSuggestionDto(line, match.Groups["desc"].Value.Trim(), price));
            }
            else
            {
                // Kein Preis erkannt: Zeile trotzdem mitnehmen, nur ohne Preis. Der Nutzer sieht und entscheidet.
                lines.Add(new ReceiptLineSuggestionDto(line, line, null));
            }
        }

        return lines;
    }
}
