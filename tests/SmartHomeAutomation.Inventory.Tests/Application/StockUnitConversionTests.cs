using SmartHomeAutomation.Inventory.Application.Services;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Inventory.Tests.Application;

public class StockUnitConversionTests
{
    [Fact]
    public void SameUnit_Unchanged() =>
        Assert.Equal(500m, StockService.ToDefaultUnit(500, MeasuringUnit.Gram, MeasuringUnit.Gram));

    [Fact]
    public void Gram_ToKilogramProduct() =>
        Assert.Equal(0.5m, StockService.ToDefaultUnit(500, MeasuringUnit.Gram, MeasuringUnit.Kilogram));

    [Fact]
    public void Tablespoon_ToMilliliterProduct() =>
        Assert.Equal(30m, StockService.ToDefaultUnit(2, MeasuringUnit.Tablespoon, MeasuringUnit.Milliliter));

    [Fact]
    public void MassToPiece_Throws() =>
        Assert.Throws<ArgumentException>(() => StockService.ToDefaultUnit(500, MeasuringUnit.Gram, MeasuringUnit.Piece));

    [Fact]
    public void Pinch_Throws_EvenForPinchProducts() =>
        Assert.Throws<ArgumentException>(() => StockService.ToDefaultUnit(1, MeasuringUnit.Pinch, MeasuringUnit.Pinch));
}
