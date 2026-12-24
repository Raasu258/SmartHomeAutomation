namespace SmartHomeAutomation.Api.Receipts;

// Setzt aus einzelnen Textblöcken wieder gedruckte Zeilen zusammen: "TOFFIFEE 15ER" links und "8,88 B" rechts
// gehören zusammen, weil sie auf derselben Höhe stehen.
// Das geht erst, wenn der Bon gerade steht. Schon bei 3° Schräglage liegt der Preis am rechten Rand eine ganze
// Zeile höher oder tiefer als sein Artikel. Deshalb: erst Neigung messen, dann ausgleichen, dann gruppieren.
internal static class ReceiptRows
{
    public static IReadOnlyList<string> Build(IReadOnlyList<TextBlock> blocks)
    {
        if (blocks.Count == 0)
            return [];

        var slope = MeasureSlope(blocks);
        var height = Median(blocks.Select(b => b.Height));

        // Höhe, auf der der Block stünde, wenn der Bon gerade läge.
        var straightened = blocks
            .Select(b => (Block: b, Y: b.CenterY - slope * b.CenterX))
            .OrderBy(b => b.Y);

        var rows = new List<List<(TextBlock Block, double Y)>>();
        foreach (var item in straightened)
        {
            // Näher als eine halbe Texthöhe an der laufenden Zeile → dieselbe Zeile.
            if (rows.Count > 0 && item.Y - rows[^1].Average(r => r.Y) < height / 2)
                rows[^1].Add(item);
            else
                rows.Add([item]);
        }

        return rows
            .Select(row => string.Join(' ', row.OrderBy(r => r.Block.LeftX).Select(r => r.Block.Text.Trim())))
            .ToList();
    }

    // Neigung als "Pixel nach unten pro Pixel nach rechts". Breite Blöcke messen genauer als kurze, deshalb zählen
    // nur die breitesten. Median statt Mittelwert: Einzelne falsch erkannte Kästen verfälschen ihn nicht.
    private static double MeasureSlope(IReadOnlyList<TextBlock> blocks)
    {
        var widest = blocks
            .Where(b => b.Width > 0)
            .OrderByDescending(b => b.Width)
            .Take(Math.Max(5, blocks.Count / 3))
            .ToList();

        return widest.Count == 0 ? 0 : Median(widest.Select(b => (b.RightY - b.LeftY) / b.Width));
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }
}
