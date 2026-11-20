using SmartHomeAutomation.Inventory.Domain;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class StockConsumptionTests
{
    private static readonly Guid Milk = Guid.NewGuid();
    private static readonly Guid Fridge = Guid.NewGuid();

    private static StockEntry Batch(decimal amount, DateOnly? bestBefore = null) =>
        new(Milk, Fridge, amount, bestBefore);

    [Fact]
    public void Entry_Consume_PartiallyReducesAmount()
    {
        var entry = Batch(1.5m);

        var taken = entry.Consume(0.5m);

        Assert.Equal(0.5m, taken);
        Assert.Equal(1m, entry.Amount);
        Assert.False(entry.IsEmpty);
    }

    [Fact]
    public void Entry_Consume_TakesAtMostAvailable()
    {
        var entry = Batch(1m);

        var taken = entry.Consume(3m);

        Assert.Equal(1m, taken);
        Assert.True(entry.IsEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Entry_Consume_RejectsNonPositiveAmount(decimal amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Batch(1m).Consume(amount));

    [Fact]
    public void Consume_TakesEarlierBestBeforeFirst()
    {
        var later = Batch(1m, new DateOnly(2027, 5, 1));
        var earlier = Batch(1m, new DateOnly(2027, 1, 1));

        StockConsumption.Consume([later, earlier], 0.5m);

        Assert.Equal(0.5m, earlier.Amount);
        Assert.Equal(1m, later.Amount);
    }

    [Fact]
    public void Consume_SpansMultipleEntries()
    {
        var first = Batch(1m, new DateOnly(2027, 1, 1));
        var second = Batch(1m, new DateOnly(2027, 2, 1));

        StockConsumption.Consume([first, second], 1.5m);

        Assert.True(first.IsEmpty);
        Assert.Equal(0.5m, second.Amount);
    }

    [Fact]
    public void Consume_TakesEntriesWithoutBestBeforeLast()
    {
        var noDate = Batch(1m);
        var dated = Batch(1m, new DateOnly(2030, 1, 1));

        StockConsumption.Consume([noDate, dated], 1m);

        Assert.True(dated.IsEmpty);
        Assert.Equal(1m, noDate.Amount);
    }

    [Fact]
    public void Consume_InsufficientStock_ThrowsAndChangesNothing()
    {
        var first = Batch(1m, new DateOnly(2027, 1, 1));
        var second = Batch(0.5m);

        Assert.Throws<ConflictException>(() => StockConsumption.Consume([first, second], 2m));

        Assert.Equal(1m, first.Amount);
        Assert.Equal(0.5m, second.Amount);
    }

    [Fact]
    public void Consume_ExactlyAll_EmptiesEverything()
    {
        var first = Batch(1m);
        var second = Batch(0.5m);

        StockConsumption.Consume([first, second], 1.5m);

        Assert.True(first.IsEmpty);
        Assert.True(second.IsEmpty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Consume_RejectsNonPositiveAmount(decimal amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => StockConsumption.Consume([Batch(1m)], amount));
}
