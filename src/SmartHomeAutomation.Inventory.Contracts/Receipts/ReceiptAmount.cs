using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Vom Bon ("SPRITE 2L", 2 Stück) zur Lagermenge (4 Liter). Liegt in den Contracts, weil Server und UI
// dasselbe rechnen müssen. Reine Funktionen ohne Zustand.
public static partial class ReceiptAmount
{
    // Größe am Ende des Bon-Texts: "SPRITE 2L", "GOUDA 400 G", "TOFFIFEE 15ER".
    [GeneratedRegex(@"^(?<name>.*\p{L}.*?)\s+(?<amount>\d{1,5}(?:[.,]\d{1,3})?)\s*(?<unit>KG|G|ML|L|ER)\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex SizeAtEnd();

    // null = lässt sich nicht berechnen (Bon sagt "1 Stück", Lager führt Gramm). Dann muss der Nutzer die Menge
    // eintragen. Einfach die 1 zu übernehmen würde 1 Gramm einlagern.
    // packageSize: bekannte Packungsgröße in productUnit, hat Vorrang vor der Größe aus dem Text.
    public static decimal? Suggest(string text, decimal quantity, MeasuringUnit unit, MeasuringUnit productUnit, decimal? packageSize)
    {
        // Gewogen (0,82 kg) oder in Stück geführt.
        if (MeasuringUnitConversion.TryConvert(quantity, unit, productUnit, out var converted))
            return Round(converted);
        if (unit != MeasuringUnit.Piece)
            return null;

        if (packageSize is { } size)
            return Round(quantity * size);
        return ReadSize(text) is var (amount, sizeUnit) && MeasuringUnitConversion.TryConvert(amount, sizeUnit, productUnit, out var perPiece)
            ? Round(quantity * perPiece)
            : null;
    }

    // Einheit für ein neues Produkt: Liter für "SPRITE 2L", Kilogramm für gewogene Bananen, sonst Stück.
    public static MeasuringUnit SuggestUnit(string text, MeasuringUnit unit) =>
        unit == MeasuringUnit.Piece && ReadSize(text) is var (_, sizeUnit) ? sizeUnit : unit;

    // "SPRITE 2L" → "Sprite". Ohne die Größe, damit 1-l- und 2-l-Flasche dasselbe Produkt werden.
    public static string SuggestName(string text)
    {
        var name = SizeAtEnd().Match(text.Trim()) is { Success: true } match ? match.Groups["name"].Value : text;
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.Trim().ToLowerInvariant());
    }

    private static (decimal Amount, MeasuringUnit Unit)? ReadSize(string text)
    {
        var match = SizeAtEnd().Match(text.Trim());
        MeasuringUnit? unit = match.Groups["unit"].Value.ToUpperInvariant() switch
        {
            "KG" => MeasuringUnit.Kilogram,
            "G" => MeasuringUnit.Gram,
            "L" => MeasuringUnit.Liter,
            "ML" => MeasuringUnit.Milliliter,
            _ => null,   // "15ER" sagt nicht, wie viel Gramm das sind
        };
        return unit is { } known
            ? (decimal.Parse(match.Groups["amount"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture), known)
            : null;
    }

    private static decimal Round(decimal amount) => decimal.Round(amount, 3);
}
