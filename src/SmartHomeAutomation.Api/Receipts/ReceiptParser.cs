using System.Globalization;
using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Receipts;

// Text ist der Artikel, wie er auf dem Bon steht. Ohne Mengenzeile ist es 1 Stück. Price null = Zeile nicht verstanden.
internal sealed record ReceiptItem(string Text, decimal? Price, decimal Quantity = 1, MeasuringUnit Unit = MeasuringUnit.Piece);

// Macht aus den Zeilen eines deutschen Kassenzettels eine Artikelliste.
//
//   Rewe, Edeka, Kaufland:               Aldi:
//     TOFFIFEE 15ER        8,88 B          2 x 2,99 €
//       8 Stk x 1,11                       OBSTMIX IM BECHER    5,98
//
// Mal steht die Menge unter dem Artikel, mal darüber. Statt Läden zu unterscheiden, rechnet der Parser nach:
// 8 × 1,11 = 8,88, also gehört die Menge zu Toffifee. Passt sie zu keinem Nachbarn, wird sie ignoriert
// (z. B. Pfand). Der Artikel zählt dann als 1 Stück und der Nutzer sieht das vor dem Buchen.
internal static partial class ReceiptParser
{
    // Menge × Einzelpreis darf um einen Cent abweichen (Rundung beim Wiegen).
    private const decimal PriceTolerance = 0.011m;

    // "TOFFIFEE 15ER 8,88 B". Stehen mehrere Preise in der Zeile ("PFAND 0,25 EURO 0,50 A *"), zählt der letzte.
    [GeneratedRegex(@"^(?<text>.*\p{L}.*)\s(?<price>-?\d{1,4}[.,]\d{2})(?!\d)")]
    private static partial Regex ItemLine();

    // "8 Stk x 1,11", "2 x 2,99 €". \W* überspringt Satzzeichen, die die Texterkennung manchmal dazuerfindet ("x : 1,49").
    [GeneratedRegex(@"^(?<qty>\d{1,3})\s*(?:Stk|St)?\.?\s*[x×*]\W*(?<price>\d{1,4}[.,]\d{2})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex PieceLine();

    // "0,820 kg x 1,49 EUR/kg"
    [GeneratedRegex(@"^(?<qty>\d{1,3}[.,]\d{1,3})\s*kg\s*[x×*]\W*(?<price>\d{1,4}[.,]\d{2})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex WeightLine();

    [GeneratedRegex(@"^\W*(SUMME|ZU ZAHLEN|GESAMT|GESAMTSUMME|TOTAL)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EndOfItems();

    [GeneratedRegex(@"\b(PFAND|LEERGUT)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Deposit();

    // Die Texterkennung liest "0,95" manchmal als "0, 95" und "0,820" als "0, 820".
    [GeneratedRegex(@"(?<=\d)\s?([.,])\s?(?=\d{2,3}(?!\d))")]
    private static partial Regex SplitDecimal();

    private sealed record QuantityInfo(decimal Quantity, MeasuringUnit Unit, decimal UnitPrice);

    public static IReadOnlyList<ReceiptItem> Parse(IReadOnlyList<string> rows)
    {
        // Artikelbereich: vom ersten Artikel (oder dessen Mengenzeile) bis zur Summe. Davor steht nur die Adresse.
        var lines = rows
            .Select(row => SplitDecimal().Replace(row.Trim(), "$1"))
            .TakeWhile(line => !EndOfItems().IsMatch(line))
            .SkipWhile(line => ReadQuantity(line) is null && !ItemLine().IsMatch(line))
            .Where(line => line.Any(char.IsLetterOrDigit))   // Trennlinien
            .ToList();

        var quantities = lines.Select(ReadQuantity).ToList();
        var items = lines.Select((line, i) => quantities[i] is null ? ReadItem(line) : null).ToList();

        for (var i = 0; i < lines.Count; i++)
        {
            if (quantities[i] is not { } quantity)
                continue;

            foreach (var neighbor in new[] { i - 1, i + 1 })
            {
                if (neighbor < 0 || neighbor >= items.Count || items[neighbor] is not { } item || !BelongsTogether(quantity, item))
                    continue;
                items[neighbor] = item with { Quantity = quantity.Quantity, Unit = quantity.Unit };
                break;
            }
        }

        // Pfand und Rabatte sind keine Artikel. Erst hier entfernen, damit ihre Mengenzeile vorher nirgends landet.
        return items.OfType<ReceiptItem>().Where(item => item.Price is not < 0 && !Deposit().IsMatch(item.Text)).ToList();
    }

    private static bool BelongsTogether(QuantityInfo quantity, ReceiptItem item) =>
        item.Price is { } price && Math.Abs(quantity.Quantity * quantity.UnitPrice - price) <= PriceTolerance;

    // Unverständliche Zeilen bleiben ohne Preis in der Liste: Lieber eine Zeile zu viel, die man abwählt,
    // als ein Artikel, der lautlos fehlt.
    private static ReceiptItem ReadItem(string line)
    {
        var match = ItemLine().Match(line);
        return match.Success
            ? new ReceiptItem(match.Groups["text"].Value.Trim(), ReadDecimal(match.Groups["price"].Value))
            : new ReceiptItem(line, null);
    }

    private static QuantityInfo? ReadQuantity(string line)
    {
        var (match, unit) = WeightLine().Match(line) is { Success: true } weight
            ? (weight, MeasuringUnit.Kilogram)
            : (PieceLine().Match(line), MeasuringUnit.Piece);

        return match.Success && ReadDecimal(match.Groups["qty"].Value) is > 0 and var quantity
            ? new QuantityInfo(quantity, unit, ReadDecimal(match.Groups["price"].Value))
            : null;
    }

    private static decimal ReadDecimal(string value) =>
        decimal.Parse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
}
