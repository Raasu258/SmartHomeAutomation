namespace SmartHomeAutomation.Inventory.Contracts;

public static class MeasuringUnitLabels
{
    public static string ToLabel(this MeasuringUnit unit) => unit switch
    {
        MeasuringUnit.Gram => "g",
        MeasuringUnit.Kilogram => "kg",
        MeasuringUnit.Milliliter => "ml",
        MeasuringUnit.Liter => "l",
        MeasuringUnit.Piece => "Stück",
        MeasuringUnit.Tablespoon => "EL",
        MeasuringUnit.Teaspoon => "TL",
        MeasuringUnit.Pinch => "Prise",
        _ => unit.ToString()
    };
}
