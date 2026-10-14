using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class StockEntryTests
{
    private static readonly Guid Flour = Guid.NewGuid();
    private static readonly Guid Pantry = Guid.NewGuid();

    [Fact]
    public void Constructor_SetsValues()
    {
        var bestBefore = new DateOnly(2027, 3, 1);

        var entry = new StockEntry(Flour, Pantry, 1.5m, bestBefore);

        Assert.Equal(Flour, entry.ProductId);
        Assert.Equal(Pantry, entry.StorageLocationId);
        Assert.Equal(1.5m, entry.Amount);
        Assert.Equal(bestBefore, entry.BestBefore);
    }

    [Fact]
    public void BestBefore_IsOptional() =>
        Assert.Null(new StockEntry(Flour, Pantry, 1, bestBefore: null).BestBefore);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.0001)]   // mehr als 3 Nachkommastellen
    public void InvalidAmount_Throws(decimal amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new StockEntry(Flour, Pantry, amount, null));

    [Fact]
    public void EmptyIds_Throw()
    {
        Assert.Throws<ArgumentException>(() => new StockEntry(Guid.Empty, Pantry, 1, null));
        Assert.Throws<ArgumentException>(() => new StockEntry(Flour, Guid.Empty, 1, null));
    }

    [Fact]
    public void ConvertAmount_GramToKilogram()
    {
        var entry = new StockEntry(Flour, Pantry, 1500, null);

        entry.ConvertAmount(MeasuringUnit.Gram, MeasuringUnit.Kilogram);

        Assert.Equal(1.5m, entry.Amount);
    }

    [Fact]
    public void ConvertAmount_NotConvertible_ThrowsAndKeepsAmount()
    {
        var entry = new StockEntry(Flour, Pantry, 500, null);

        Assert.Throws<ArgumentException>(() => entry.ConvertAmount(MeasuringUnit.Gram, MeasuringUnit.Piece));
        Assert.Equal(500m, entry.Amount);
    }

    [Fact]
    public void ConvertAmount_TooSmallAfterConversion_Throws()
    {
        // 0,5 g wären 0,0005 kg: mehr als 3 Nachkommastellen. Lieber Fehler als still auf 0 runden.
        var entry = new StockEntry(Flour, Pantry, 0.5m, null);

        Assert.Throws<ArgumentOutOfRangeException>(() => entry.ConvertAmount(MeasuringUnit.Gram, MeasuringUnit.Kilogram));
    }
}
