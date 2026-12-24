using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Simulator.Model;

// Für die Wärme im Topf zählt das Gewicht. Ein Milliliter wiegt hier immer ein Gramm, das ist dafür genau genug.
internal static class Weight
{
    private const double GramsPerPiece = 100;   // grob: eine Tomate, ein Ei mit Schale

    public static double GramsPer(MeasuringUnit? unit) => unit switch
    {
        MeasuringUnit.Liter or MeasuringUnit.Kilogram => 1000,
        MeasuringUnit.Piece => GramsPerPiece,
        MeasuringUnit.Tablespoon => 15,
        MeasuringUnit.Teaspoon => 5,
        _ => 1
    };
}
