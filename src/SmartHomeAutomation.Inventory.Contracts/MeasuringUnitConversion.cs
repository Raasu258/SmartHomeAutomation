namespace SmartHomeAutomation.Inventory.Contracts;

// Umrechnung zwischen Einheiten derselben Art. Liegt in den Contracts, weil API, Kitchen und UI sie brauchen.
//   Masse:  g, kg
//   Volumen: ml, l, TL (5 ml), EL (15 ml) – Küchen-Standardmaße
//   Stück
//   Prise: Schätzmenge, lässt sich in nichts umrechnen
// Masse ↔ Volumen geht bewusst nicht: Dafür bräuchte man die Dichte des Produkts (1 EL Mehl ≠ 1 EL Honig).
public static class MeasuringUnitConversion
{
    private enum Dimension { Mass, Volume, Count, Estimate }

    // Faktor zur Basiseinheit der jeweiligen Art (g, ml, Stück)
    private static (Dimension Dimension, decimal Factor) Info(MeasuringUnit unit) => unit switch
    {
        MeasuringUnit.Gram => (Dimension.Mass, 1m),
        MeasuringUnit.Kilogram => (Dimension.Mass, 1000m),
        MeasuringUnit.Milliliter => (Dimension.Volume, 1m),
        MeasuringUnit.Liter => (Dimension.Volume, 1000m),
        MeasuringUnit.Teaspoon => (Dimension.Volume, 5m),
        MeasuringUnit.Tablespoon => (Dimension.Volume, 15m),
        MeasuringUnit.Piece => (Dimension.Count, 1m),
        MeasuringUnit.Pinch => (Dimension.Estimate, 1m),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unbekannte Einheit.")
    };

    // Prise ist nur zu sich selbst "umrechenbar".
    public static bool CanConvertTo(this MeasuringUnit from, MeasuringUnit to)
    {
        var (fromDimension, _) = Info(from);
        return fromDimension == Info(to).Dimension && (fromDimension != Dimension.Estimate || from == to);
    }

    // Eine Prise Salz zählt nicht für Bestand oder Einkauf. Rezepte dürfen sie trotzdem bei jedem Produkt nutzen.
    public static bool IsEstimate(this MeasuringUnit unit) => Info(unit).Dimension == Dimension.Estimate;

    public static bool TryConvert(decimal amount, MeasuringUnit from, MeasuringUnit to, out decimal result)
    {
        result = 0;
        if (!from.CanConvertTo(to))
            return false;

        result = amount * Info(from).Factor / Info(to).Factor;
        return true;
    }
}
