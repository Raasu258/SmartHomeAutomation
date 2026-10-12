using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

// Grundlage für Rezepte (welche Einheit passt zum Produkt?) und später fürs Verbrauchen aus dem Bestand.
public class MeasuringUnitConversionTests
{
    [Theory]
    [InlineData(1, MeasuringUnit.Kilogram, MeasuringUnit.Gram, 1000)]
    [InlineData(250, MeasuringUnit.Gram, MeasuringUnit.Kilogram, 0.25)]
    [InlineData(2, MeasuringUnit.Liter, MeasuringUnit.Milliliter, 2000)]
    [InlineData(2, MeasuringUnit.Tablespoon, MeasuringUnit.Milliliter, 30)]
    [InlineData(3, MeasuringUnit.Teaspoon, MeasuringUnit.Tablespoon, 1)]
    [InlineData(4, MeasuringUnit.Piece, MeasuringUnit.Piece, 4)]
    public void TryConvert_SameDimension(double amount, MeasuringUnit from, MeasuringUnit to, double expected)
    {
        Assert.True(MeasuringUnitConversion.TryConvert((decimal)amount, from, to, out var result));
        Assert.Equal((decimal)expected, result);
    }

    [Theory]
    [InlineData(MeasuringUnit.Gram, MeasuringUnit.Milliliter)]      // Masse ↔ Volumen bräuchte die Dichte
    [InlineData(MeasuringUnit.Tablespoon, MeasuringUnit.Gram)]      // 1 EL Zucker ≠ 1 EL Mehl
    [InlineData(MeasuringUnit.Piece, MeasuringUnit.Gram)]           // Wie schwer ist "1 Zwiebel"?
    [InlineData(MeasuringUnit.Pinch, MeasuringUnit.Gram)]
    public void TryConvert_DifferentDimension_Fails(MeasuringUnit from, MeasuringUnit to)
    {
        Assert.False(from.CanConvertTo(to));
        Assert.False(MeasuringUnitConversion.TryConvert(1, from, to, out _));
    }

    [Fact]
    public void Pinch_IsEstimate_AndOnlyConvertibleToItself()
    {
        Assert.True(MeasuringUnit.Pinch.IsEstimate());
        Assert.True(MeasuringUnit.Pinch.CanConvertTo(MeasuringUnit.Pinch));
        Assert.False(MeasuringUnit.Gram.IsEstimate());
    }

    [Fact]
    public void EveryUnit_IsHandled()
    {
        // Schlägt fehl, wenn jemand eine neue Einheit ins Enum aufnimmt, aber die Umrechnung vergisst.
        foreach (var unit in Enum.GetValues<MeasuringUnit>())
            Assert.True(unit.CanConvertTo(unit), $"{unit} fehlt in MeasuringUnitConversion.");
    }
}
