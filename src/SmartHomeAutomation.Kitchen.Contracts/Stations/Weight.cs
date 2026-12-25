using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Gewichte in Gramm. Der Planer prüft damit, ob das Band alles tragen kann, der Simulator rechnet Wärme und Motor.
public static class Weight
{
    public const double Pot = 1000;   // leer
    public const double Box = 250;    // leer, Edelstahl
    public const double MaxInContainer = 3000;   // so viel hält der Greifer, wenn er einen ganzen Behälter holt
    public const double MaxInBox = 1000;   // 1 l. Mehr kommt in mehreren Dosen

    // So viel Gramm Wasser saugt ein Gramm Trockenes beim Kochen auf. Passt für Couscous, Reis und Linsen, Nudeln nehmen etwas weniger.
    public const double SoakedUpPerGram = 1.75;

    public static bool IsLiquid(MeasuringUnit? unit) => unit is MeasuringUnit.Milliliter or MeasuringUnit.Liter;

    // Ein Milliliter wiegt hier immer ein Gramm. Stück ist grob geschätzt: eine Tomate, ein Ei mit Schale.
    public static double GramsPer(MeasuringUnit? unit) => unit switch
    {
        MeasuringUnit.Liter or MeasuringUnit.Kilogram => 1000,
        MeasuringUnit.Piece => 100,
        MeasuringUnit.Tablespoon => 15,
        MeasuringUnit.Teaspoon => 5,
        _ => 1
    };
}
