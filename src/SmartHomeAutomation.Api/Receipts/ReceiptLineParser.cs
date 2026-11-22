using System.Globalization;
using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Receipts;

internal sealed record ParsedReceiptLine(
    string RawText, string Description, decimal? Price, decimal Quantity, MeasuringUnit Unit, decimal? UnitPrice);

// Header: alles vor dem ersten Artikel (Ladenname, Adresse, Steuernummer). Daraus wird der Laden erkannt.
internal sealed record ParsedReceipt(IReadOnlyList<string> Header, IReadOnlyList<ParsedReceiptLine> Lines);

// Heuristik für deutsche Kassenzettel (am Rewe-eBon entwickelt, Edeka/Kaufland/Aldi sind ähnlich aufgebaut):
//   REWE Markt GmbH                    ← Kopf, bis zur ersten Zeile mit Preis am Ende
//   TOFFIFEE 15ER            8,88 B   ← Artikel: Name, Preis, MwSt-Buchstabe
//     8 Stk x    1,11                 ← Menge zum Artikel darüber
//   BANANE                   1,23 B
//     0,820 kg x   1,49 EUR/kg        ← gewogene Ware
//   ---------------
//   SUMME           EUR     45,44     ← Ende der Artikel, danach kommt nur noch Zahlung/Steuer/Werbung
// Unbekannte Zeilen zwischen den Artikeln bleiben drin (ohne Preis): Lieber eine Zeile zu viel, die man im UI
// abwählt, als ein Artikel, der lautlos fehlt. Pfand und Rabatte sind keine Artikel und fallen raus.
internal static class ReceiptLineParser
{
    // "TOFFIFEE 15ER   8,88 B", "PFAND 0,25 EURO   0,50 A *"
    private static readonly Regex PriceAtEnd = new(
        @"^(?<desc>.+?)\s+(?<price>-?\d{1,4}[.,]\d{2})\s*[A-Za-z]?\s*\*?$",
        RegexOptions.Compiled);

    // "8 Stk x 1,11", "2 St x 0,99", "2 x 0,99"
    private static readonly Regex PieceQuantity = new(
        @"^(?<qty>\d{1,3})\s*(?:Stk\.?|St\.?)?\s*[xX*]\s*(?<unit>\d{1,4}[.,]\d{2})(?:\s*EUR)?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "0,820 kg x 1,49 EUR/kg"
    private static readonly Regex WeightQuantity = new(
        @"^(?<qty>\d{1,3}[.,]\d{1,3})\s*kg\s*[xX*]\s*(?<unit>\d{1,4}[.,]\d{2})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EndOfItems = new(
        @"^(SUMME|ZU ZAHLEN|GESAMTSUMME|TOTAL)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "------", "======", "****"
    private static readonly Regex Separator = new(@"^[-=*_\s]+$", RegexOptions.Compiled);

    private static readonly Regex Deposit = new(@"\b(PFAND|LEERGUT)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static ParsedReceipt Parse(string text)
    {
        var header = new List<string>();
        var lines = new List<ParsedReceiptLine>();
        var inItems = false;
        // Index der Zeile, zu der eine folgende Mengenzeile gehört. -1 = keine (z. B. nach Pfand).
        var lastItem = -1;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            if (!inItems)
            {
                if (!PriceAtEnd.IsMatch(line))
                {
                    header.Add(line);
                    continue;
                }
                inItems = true;
            }

            if (EndOfItems.IsMatch(line))
                break;
            if (Separator.IsMatch(line))
                continue;

            // Vor dem Preis prüfen: "2 Stk x 2,29" sieht für PriceAtEnd auch wie ein Artikel aus.
            if (TryParseQuantity(line, out var quantity, out var unit, out var unitPrice))
            {
                if (lastItem >= 0)
                    lines[lastItem] = lines[lastItem] with { Quantity = quantity, Unit = unit, UnitPrice = unitPrice };
                lastItem = -1;
                continue;
            }

            var match = PriceAtEnd.Match(line);
            if (!match.Success)
            {
                lines.Add(new ParsedReceiptLine(line, line, null, 1, MeasuringUnit.Piece, null));
                lastItem = lines.Count - 1;
                continue;
            }

            var description = match.Groups["desc"].Value.Trim();
            var price = ParseDecimal(match.Groups["price"].Value);

            // Pfand und Rabatte (negativer Preis) nicht als Artikel. Ihre Mengenzeile darf auch nicht beim Artikel davor landen.
            if (price < 0 || Deposit.IsMatch(description))
            {
                lastItem = -1;
                continue;
            }

            lines.Add(new ParsedReceiptLine(line, description, price, 1, MeasuringUnit.Piece, null));
            lastItem = lines.Count - 1;
        }

        return new ParsedReceipt(header, lines);
    }

    private static bool TryParseQuantity(string line, out decimal quantity, out MeasuringUnit unit, out decimal unitPrice)
    {
        var match = WeightQuantity.Match(line);
        unit = MeasuringUnit.Kilogram;
        if (!match.Success)
        {
            match = PieceQuantity.Match(line);
            unit = MeasuringUnit.Piece;
        }

        quantity = match.Success ? ParseDecimal(match.Groups["qty"].Value) : 0;
        unitPrice = match.Success ? ParseDecimal(match.Groups["unit"].Value) : 0;
        return match.Success && quantity > 0;
    }

    // Die Regexe lassen nur "1,23" bzw. "1.23" durch, ohne Tausendertrennzeichen.
    private static decimal ParseDecimal(string value) =>
        decimal.Parse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
}
