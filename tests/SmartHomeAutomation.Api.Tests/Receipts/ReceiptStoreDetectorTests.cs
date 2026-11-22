using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.Api.Tests.Receipts;

public class ReceiptStoreDetectorTests
{
    private static readonly StoreDto Rewe = new(Guid.NewGuid(), "Rewe");
    private static readonly StoreDto ReweCity = new(Guid.NewGuid(), "REWE City");
    private static readonly StoreDto Edeka = new(Guid.NewGuid(), "Edeka");

    [Fact]
    public void StoreNameInHeader_IsDetected_IgnoringCase()
    {
        var storeId = ReceiptStoreDetector.Detect(["REWE Sophie Walther oHG", "Europakreuzung 1a"], [Edeka, Rewe]);

        Assert.Equal(Rewe.Id, storeId);
    }

    [Fact]
    public void LongestMatchingName_Wins()
    {
        var storeId = ReceiptStoreDetector.Detect(["REWE City Gotha"], [Rewe, ReweCity]);

        Assert.Equal(ReweCity.Id, storeId);
    }

    [Fact]
    public void NameInsideAnotherWord_DoesNotCount()
    {
        Assert.Null(ReceiptStoreDetector.Detect(["Prewetzki Bäckerei"], [Rewe]));
    }

    [Fact]
    public void UnknownStore_IsNull()
    {
        Assert.Null(ReceiptStoreDetector.Detect(["Lidl Dienstleistung GmbH"], [Rewe, Edeka]));
    }
}
