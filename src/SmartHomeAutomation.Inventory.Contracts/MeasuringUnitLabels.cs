namespace SmartHomeAutomation.Inventory.Contracts;

public static class MeasuringUnitLabels
{
    public static string ToLabel(this MeasuringUnit unit) => unit switch
    {
        MeasuringUnit.Gram => "g",
        MeasuringUnit.Kilogram => "kg",
        MeasuringUnit.Milliliter => "ml",
        MeasuringUnit.Liter => "l",
        MeasuringUnit.Piece => T("Stück"),
        MeasuringUnit.Tablespoon => T("EL"),
        MeasuringUnit.Teaspoon => T("TL"),
        MeasuringUnit.Pinch => T("Prise"),
        _ => unit.ToString()
    };
}
