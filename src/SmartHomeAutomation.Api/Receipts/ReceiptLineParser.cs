using System.Globalization;
using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Receipts;

internal sealed record ParsedReceiptLine(
    string RawText, string Description, decimal? Price, decimal Quantity, MeasuringUnit Unit, decimal? UnitPrice);

// Header: alles vor dem ersten Artikel (Ladenname, Adresse, Steuernummer). Daraus wird der Laden erkannt.
internal sealed record ParsedReceipt(IReadOnlyList<string> Header, IReadOnlyList<ParsedReceiptLine> Lines);

// Heuristik für deutsche Kassenzettel. Zwei Reihenfolgen von Artikel- und Mengenzeile sind beobachtet,
// beide werden unterstützt:
//   Rewe/Edeka/Kaufland: Menge NACH dem Artikel, Preis mit MwSt-Buchstabe
//     TOFFIFEE 15ER            8,88 B
//       8 Stk x    1,11
//   Aldi: Menge VOR dem Artikel, kein MwSt-Buchstabe
//     2 x 2,99 €
//     OBSTMIX IM BECHER        5,98
// Statt eine Reihenfolge fest anzunehmen, werden alle Zeilen zuerst klassifiziert (Artikel / Menge /
// Pfand / Trenner / Ende). Ein Artikel hat fast immer auf GENAU EINER Seite eine Mengenzeile und auf der
// anderen einfach den nächsten Artikel -- rein von der Nachbarschaft her sieht das in beide Richtungen
// gleich aus, "zuerst danach, sonst davor probieren" würde bei Rewe z. B. die Menge des einen Artikels
// dem nächsten zuschlagen. Die Reihenfolge lässt sich aber am MwSt-Buchstaben ablesen, den PriceAtEnd
// mitfängt: Rewe/Edeka/Kaufland drucken ihn hinter jedem Preis ("8,88 B"), Aldi gar nicht ("5,98"). Haben
// die meisten erkannten Artikelzeilen im Beleg keinen Buchstaben, wird die Menge VOR dem Artikel gesucht,
// sonst DAHINTER -- einheitlich für den ganzen Beleg, nicht pro Zeile. Ein Trenner zwischen Mengen- und
// Artikelzeile wird dabei übersprungen. So funktioniert auch ein unbekannter Laden automatisch, solange
// er innerhalb eines Belegs konsequent eine der beiden Reihenfolgen verwendet.
// Unbekannte Zeilen zwischen den Artikeln bleiben drin (ohne Preis): Lieber eine Zeile zu viel, die man im
// UI abwählt, als ein Artikel, der lautlos fehlt. Pfand und Rabatte sind keine Artikel und fallen raus.
internal static class ReceiptLineParser
{
    // "TOFFIFEE 15ER   8,88 B", "PFAND 0,25 EURO   0,50 A *", "BANANEN   1,69" (Aldi, ohne Buchstabe).
    // "desc" ist gierig, nicht `.+?`: Bei OCR-Zeilen mit mehreren Zahlen (z. B. einer Mengenangabe, die
    // trotz TryParseQuantity nicht erkannt wurde) soll die LETZTE wie ein Preis aussehende Zahl gewinnen.
    // Alles nach dem Preis (MwSt-Buchstabe, "*", aber auch von Tesseract erfundener Müll wie "€2" oder
    // "€ |") wird absichtlich NICHT mehr bis zum Zeilenende durchgematcht -- sonst reicht ein einzelnes
    // Fantasiezeichen hinter einem korrekt gelesenen Preis, damit die ganze Zeile nicht mehr matcht und
    // der Preis verloren geht (beobachtet an einem echten, etwas verrauschten Aldi-Foto).
    private static readonly Regex PriceAtEnd = new(
        @"^(?<desc>.+)\s+(?<price>-?\d{1,4}[.,]\d{2})(?:\s*(?<vat>[A-Za-z]))?",
        RegexOptions.Compiled);

    // "8 Stk x 1,11", "2 St x 0,99", "2 x 0,99", "2 x 2,99 €" (Aldi)
    private static readonly Regex PieceQuantity = new(
        @"^(?<qty>\d{1,3})\s*(?:Stk\.?|St\.?)?\s*[xX*]\s*(?<unit>\d{1,4}[.,]\d{2})(?:\s*(?:EUR|€))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "0,820 kg x 1,49 EUR/kg", "1,424 kg x 1,19 €/kg" (Aldi)
    private static readonly Regex WeightQuantity = new(
        @"^(?<qty>\d{1,3}[.,]\d{1,3})\s*kg\s*[xX*]\s*(?<unit>\d{1,4}[.,]\d{2})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EndOfItems = new(
        @"^(SUMME|ZU ZAHLEN|GESAMTSUMME|TOTAL)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "------", "======", "****"
    private static readonly Regex Separator = new(@"^[-=*_\s]+$", RegexOptions.Compiled);

    private static readonly Regex Deposit = new(@"\b(PFAND|LEERGUT)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "5,98 € 1", "1,69 € |" -- nichts außer einem Preis (plus evtl. Müll dahinter) am Zeilenanfang.
    private static readonly Regex PriceOnly = new(@"^-?\d{1,4}[.,]\d{2}", RegexOptions.Compiled);

    private enum LineKind { Item, Quantity, Blocked, Separator, Other }

    public static ParsedReceipt Parse(string text)
    {
        var contentLines = MergeSplitLines(
            text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList());

        // Kopf: alles vor der ersten Artikel- oder Mengenzeile (bei Aldi kommt die Mengenzeile zuerst).
        var itemsStart = contentLines.FindIndex(l => PriceAtEnd.IsMatch(l) || TryParseQuantity(l, out _, out _, out _));
        if (itemsStart < 0)
            return new ParsedReceipt(contentLines, []);

        var header = contentLines.Take(itemsStart).ToList();
        var itemsRegion = new List<string>();
        foreach (var line in contentLines.Skip(itemsStart))
        {
            if (EndOfItems.IsMatch(line))
                break;
            itemsRegion.Add(line);
        }

        var kinds = new LineKind[itemsRegion.Count];
        var items = new ParsedReceiptLine?[itemsRegion.Count];
        var quantities = new (decimal Quantity, MeasuringUnit Unit, decimal UnitPrice)?[itemsRegion.Count];
        var itemsWithVat = 0;
        var itemsWithoutVat = 0;

        for (var i = 0; i < itemsRegion.Count; i++)
        {
            var line = itemsRegion[i];

            if (Separator.IsMatch(line))
            {
                kinds[i] = LineKind.Separator;
                continue;
            }

            if (TryParseQuantity(line, out var quantity, out var unit, out var unitPrice))
            {
                kinds[i] = LineKind.Quantity;
                quantities[i] = (quantity, unit, unitPrice);
                continue;
            }

            var match = PriceAtEnd.Match(line);
            if (!match.Success)
            {
                kinds[i] = LineKind.Other;
                items[i] = new ParsedReceiptLine(line, line, null, 1, MeasuringUnit.Piece, null);
                continue;
            }

            if (match.Groups["vat"].Success) itemsWithVat++; else itemsWithoutVat++;

            var description = match.Groups["desc"].Value.Trim();
            var price = ParseDecimal(match.Groups["price"].Value);

            // Pfand und Rabatte (negativer Preis) sind keine Artikel. Sie blockieren auch, damit ihre
            // Mengenzeile nicht über sie hinweg bei einem echten Artikel auf der anderen Seite landet.
            if (price < 0 || Deposit.IsMatch(description))
            {
                kinds[i] = LineKind.Blocked;
                continue;
            }

            kinds[i] = LineKind.Item;
            items[i] = new ParsedReceiptLine(line, description, price, 1, MeasuringUnit.Piece, null);
        }

        // Mehrheitsentscheid für den ganzen Beleg: ohne MwSt-Buchstabe -> Aldi-Reihenfolge (Menge davor).
        var quantityPrecedesItem = itemsWithoutVat > itemsWithVat;
        AttachQuantities(kinds, items, quantities, quantityPrecedesItem);

        var lines = items.Where(item => item is not null).Select(item => item!).ToList();
        return new ParsedReceipt(header, lines);
    }

    // Hängt jede Mengenzeile an den Artikel auf der laut quantityPrecedesItem erwarteten Seite, mit der
    // jeweils anderen Seite als Rückfalloption (falls diese Zeile die einzige ihrer Art ohne den sonst
    // üblichen Nachbarn ist). Ein Trenner dazwischen wird übersprungen. Zeigt die erwartete Seite auf eine
    // Pfand-/Rabattzeile, gehört die Mengenangabe zu DIESER (z. B. "2 Stk x 0,25" Pfandflaschen) und wird
    // verworfen, statt über sie hinweg einen falschen Artikel zu verändern.
    private static void AttachQuantities(
        LineKind[] kinds, ParsedReceiptLine?[] items,
        (decimal Quantity, MeasuringUnit Unit, decimal UnitPrice)?[] quantities, bool quantityPrecedesItem)
    {
        var claimed = new bool[items.Length];
        var step = quantityPrecedesItem ? 1 : -1;

        for (var i = 0; i < kinds.Length; i++)
        {
            if (kinds[i] != LineKind.Quantity)
                continue;

            if (FindNeighborKind(i, step, kinds) == LineKind.Blocked)
                continue;

            var target = FindFreeItem(i, step, kinds, items, claimed) ?? FindFreeItem(i, -step, kinds, items, claimed);
            if (target is not { } index)
                continue;

            claimed[index] = true;
            var (quantity, unit, unitPrice) = quantities[i]!.Value;
            items[index] = items[index]! with { Quantity = quantity, Unit = unit, UnitPrice = unitPrice };
        }
    }

    private static int? FindFreeItem(int from, int step, LineKind[] kinds, ParsedReceiptLine?[] items, bool[] claimed)
    {
        var i = SkipSeparators(from, step, kinds);
        return i >= 0 && i < kinds.Length && items[i] is not null && !claimed[i] ? i : null;
    }

    private static LineKind? FindNeighborKind(int from, int step, LineKind[] kinds)
    {
        var i = SkipSeparators(from, step, kinds);
        return i >= 0 && i < kinds.Length ? kinds[i] : null;
    }

    private static int SkipSeparators(int from, int step, LineKind[] kinds)
    {
        var i = from + step;
        while (i >= 0 && i < kinds.Length && kinds[i] == LineKind.Separator)
            i += step;
        return i;
    }

    // RapidOcr (anders als Tesseract) erkennt oft Artikelname und Preis als zwei getrennte Textblöcke
    // statt als eine durchgehende Zeile -- auf Fotos mit Kameraschräglage liegt die rechte Preis-Spalte
    // dabei messbar höher/tiefer als der linke Name derselben gedruckten Zeile, Zusammenfügen anhand der
    // Pixelposition scheitert daran (siehe ReceiptExtractor). Deshalb hier rein nach Reihenfolge: Eine
    // reine Textzeile (kein Preis, keine erkannte Menge) gefolgt von einer Zeile, die NUR aus einem Preis
    // besteht, wird vor der eigentlichen Klassifizierung zu einer Zeile zusammengefügt.
    private static List<string> MergeSplitLines(List<string> lines)
    {
        var merged = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var isBareText = !PriceAtEnd.IsMatch(line) && !TryParseQuantity(line, out _, out _, out _);
            var nextIsPriceOnly = i + 1 < lines.Count
                && PriceOnly.IsMatch(lines[i + 1])
                && !TryParseQuantity(lines[i + 1], out _, out _, out _);

            if (isBareText && nextIsPriceOnly)
            {
                merged.Add($"{line} {lines[i + 1]}");
                i++;
            }
            else
            {
                merged.Add(line);
            }
        }

        return merged;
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
