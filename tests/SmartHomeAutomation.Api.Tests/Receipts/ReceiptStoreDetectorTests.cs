using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.Api.Tests.Receipts;

public class ReceiptStoreDetectorTests
{
    private static readonly StoreDto Rewe = new(Guid.NewGuid(), "Rewe");
    private static readonly StoreDto ReweCity = new(Guid.NewGuid(), "REWE City");
    private static readonly StoreDto AldiSued = new(Guid.NewGuid(), "Aldi Süd");

    [Theory]
    [InlineData("REWE Sophie Walther oHG")]
    [InlineData("R E W E")]          // gesperrt gedrucktes Logo
    [InlineData("www.rewe.de")]
    public void CreatedStore_IsFound(string header)
    {
        Assert.Equal(new DetectedStore(Rewe.Id, "Rewe"), ReceiptStoreDetector.Detect([header, "99867 Gotha"], [AldiSued, Rewe]));
    }

    [Fact]
    public void Umlauts_AreComparedLoosely()
    {
        Assert.Equal(AldiSued.Id, ReceiptStoreDetector.Detect(["ALDI SUED"], [Rewe, AldiSued])?.Id);
    }

    [Fact]
    public void LongestName_Wins()
    {
        Assert.Equal(ReweCity.Id, ReceiptStoreDetector.Detect(["REWE City Gotha"], [Rewe, ReweCity])?.Id);
    }

    // Der Laden steht auf dem Bon, ist aber noch nicht angelegt: Das UI kann ihn dann anbieten.
    [Fact]
    public void KnownChainWithoutStore_HasNameButNoId()
    {
        Assert.Equal(new DetectedStore(null, "Lidl"), ReceiptStoreDetector.Detect(["Lidl Dienstleistung GmbH"], [Rewe]));
    }

    [Fact]
    public void NameBelowTheHeader_IsFoundToo()
    {
        string[] rows = ["1", "2", "3", "4", "5", "6", "MILCH 0,99", "Danke, Ihr LIDL Team"];

        Assert.Equal("Lidl", ReceiptStoreDetector.Detect(rows, [])?.Name);
    }

    [Theory]
    [InlineData("Prewetzki Bäckerei")]   // "rewe" steckt mitten im Wort
    [InlineData("Bioladen Gotha")]
    public void UnknownStore_IsNull(string header)
    {
        Assert.Null(ReceiptStoreDetector.Detect([header], [Rewe]));
    }
}
