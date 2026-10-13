using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class StorageLocationTests
{
    [Fact]
    public void Constructor_TrimsName_AndSetsKind()
    {
        var location = new StorageLocation(" Kühlschrank ", StorageKind.Fridge);

        Assert.Equal("Kühlschrank", location.Name);
        Assert.Equal(StorageKind.Fridge, location.Kind);
    }

    [Fact]
    public void ChangeKind_UndefinedEnumValue_Throws()
    {
        // Per JSON kommt auch "kind": 99 durch. Die Entity ist die letzte Stelle, die das abfängt.
        var location = new StorageLocation("Keller", StorageKind.Ambient);

        Assert.Throws<ArgumentOutOfRangeException>(() => location.ChangeKind((StorageKind)99));
    }

    [Fact]
    public void Rename_TooLong_Throws()
    {
        var location = new StorageLocation("Keller", StorageKind.Ambient);

        Assert.Throws<ArgumentOutOfRangeException>(() => location.Rename(new string('a', StorageLocation.MaxNameLength + 1)));
    }
}

public class StoreTests
{
    [Fact]
    public void Constructor_TrimsName()
    {
        Assert.Equal("Rewe", new Store("  Rewe ").Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Blank_Throws(string name) =>
        Assert.ThrowsAny<ArgumentException>(() => new Store(name));
}

public class ProductCategoryTests
{
    [Fact]
    public void Constructor_TrimsName()
    {
        Assert.Equal("Putzmittel", new ProductCategory("  Putzmittel ").Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Blank_Throws(string name) =>
        Assert.ThrowsAny<ArgumentException>(() => new ProductCategory(name));

    [Fact]
    public void Rename_TooLong_Throws()
    {
        var category = new ProductCategory("Putzmittel");

        Assert.Throws<ArgumentOutOfRangeException>(() => category.Rename(new string('a', ProductCategory.MaxNameLength + 1)));
    }
}
