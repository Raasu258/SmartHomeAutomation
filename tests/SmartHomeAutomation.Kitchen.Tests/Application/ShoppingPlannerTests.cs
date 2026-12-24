using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class ShoppingPlannerTests
{
    // Bedarf, Mindestbestand, frei → zu kaufen
    [Theory]
    [InlineData(300, null, 500, 0)]     // genug da
    [InlineData(300, null, 100, 200)]   // Job braucht mehr
    [InlineData(0, 500.0, 100, 400)]    // unter Mindestbestand
    [InlineData(300, 500.0, 600, 200)]  // reicht zum Kochen, danach aber unter Mindestbestand
    [InlineData(0, 500.0, 500, 0)]      // genau Mindestbestand
    public void Missing_IsNeedPlusMinimumMinusFree(double need, double? minimum, double free, double expected)
    {
        var flour = Product("Mehl", (decimal?)minimum);

        var shortages = Plan([flour], need == 0 ? [] : [new(flour.Id, (decimal)need, MeasuringUnit.Gram)], new() { [flour.Id] = (decimal)free });

        Assert.Equal((decimal)expected, shortages.Sum(s => s.Amount));
    }

    [Fact]
    public void NeedsOfSeveralJobs_AreAddedUp_InTheUnitOfTheProduct()
    {
        var flour = Product("Mehl");

        var shortage = Assert.Single(Plan([flour], [new(flour.Id, 300, MeasuringUnit.Gram), new(flour.Id, 1, MeasuringUnit.Kilogram)], []));

        Assert.Equal((1300m, MeasuringUnit.Gram), (shortage.Amount, shortage.Unit));
    }

    [Fact]
    public void ArchivedProduct_HasNoMinimum_ButIsBoughtForAJob()
    {
        var flour = Product("Mehl", 500) with { IsArchived = true };

        Assert.Empty(Plan([flour], [], []));
        Assert.Equal(200, Assert.Single(Plan([flour], [new(flour.Id, 200, MeasuringUnit.Gram)], [])).Amount);
    }

    [Fact]
    public void PinchTapWaterAndDeletedProducts_AreNotBought()
    {
        var salt = Product("Salz");
        var water = Product("Wasser") with { IsAlwaysAvailable = true };

        Assert.Empty(Plan([salt, water],
            [new(salt.Id, 1, MeasuringUnit.Pinch), new(water.Id, 1000, MeasuringUnit.Gram), new(Guid.NewGuid(), 5, MeasuringUnit.Gram)], []));
    }

    [Fact]
    public void AbsurdAmount_IsCapped_SoTheListStillWorks()
    {
        var flour = Product("Mehl");

        var shortage = Assert.Single(Plan([flour], [new(flour.Id, 9_000_000, MeasuringUnit.Kilogram)], []));

        Assert.NotNull(new ShoppingItem(shortage.ProductId, shortage.ProductName, shortage.Amount, shortage.Unit));
    }

    // ---- Häkchen auf der Liste ----

    [Fact]
    public void CheckedItem_StaysChecked_WhenLessIsMissing_ButReopens_WhenMoreIsMissing()
    {
        var item = new ShoppingItem(Guid.NewGuid(), "Mehl", 500, MeasuringUnit.Gram);
        item.SetDone(true);

        item.ChangeShortage("Mehl", 300, MeasuringUnit.Gram);
        Assert.True(item.IsDone);

        item.ChangeShortage("Mehl", 301, MeasuringUnit.Gram);
        Assert.False(item.IsDone);
    }

    [Fact]
    public void UndefinedUnit_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShoppingItem(Guid.NewGuid(), "Mehl", 500, (MeasuringUnit)99));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankText_Throws(string text) => Assert.Throws<ArgumentException>(() => new ShoppingItem(text));

    private static IReadOnlyList<Shortage> Plan(ProductDto[] products, ProductAmount[] needs, Dictionary<Guid, decimal> free)
    {
        var byId = products.ToDictionary(p => p.Id);
        return ShoppingPlanner.FindShortages(StockComparison.Compare(needs, byId, free), byId, free);
    }

    private static ProductDto Product(string name, decimal? minimum = null) => new(
        Guid.NewGuid(), name, MeasuringUnit.Gram, ProductOrigin.UserCreated, false, null, DateTime.UtcNow,
        null, null, null, null, [], minimum, false);
}
