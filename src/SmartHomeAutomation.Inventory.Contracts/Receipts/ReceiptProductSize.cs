using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Trennt eine Packungsgröße vom Ende eines Kassenzettel-Texts: "SPRITE 2L" -> Name "SPRITE", 2 Liter.
// Ohne das würde "Fehlende anlegen" für jede Größe ("2L", "1L", "500ML") ein eigenes Produkt anlegen statt
// eine Variante des einen Produkts. "ER" (Stückzahl je Packung, z. B. "15ER") wird nur aus dem Namen entfernt,
// liefert aber keine Maßeinheit -- das ist keine Gewichts-/Volumenangabe. Liegt in den Contracts wie
// MeasuringUnitConversion, weil sowohl Api als auch UI es brauchen.
public static class ReceiptProductSize
{
    private static readonly Regex TrailingSize = new(
        @"^(?<name>.+?)\s+(?<qty>\d+(?:[.,]\d+)?)\s*(?<unit>ML|KG|L|G|ER)\.?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Amount/Unit sind nur bei ML/L/G/KG gesetzt, nicht bei "ER".
    public static (string Name, decimal? Amount, MeasuringUnit? Unit)? TrySplit(string text)
    {
        var match = TrailingSize.Match(text.Trim());
        if (!match.Success)
            return null;

        var name = match.Groups["name"].Value.Trim();
        if (name.Length == 0)
            return null;

        var unit = match.Groups["unit"].Value.ToUpperInvariant() switch
        {
            "ML" => MeasuringUnit.Milliliter,
            "L" => MeasuringUnit.Liter,
            "G" => MeasuringUnit.Gram,
            "KG" => MeasuringUnit.Kilogram,
            _ => (MeasuringUnit?)null,
        };
        if (unit is null)
            return (name, null, null);

        var amount = decimal.Parse(match.Groups["qty"].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
        return (name, amount, unit);
    }

    // Nur der bereinigte Name, z. B. für den Produkt-Namen beim Anlegen.
    public static string StripTrailingSize(string text) => TrySplit(text)?.Name ?? text;
}
