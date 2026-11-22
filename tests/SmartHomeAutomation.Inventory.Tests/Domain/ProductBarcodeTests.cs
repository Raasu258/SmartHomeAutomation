using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

// Die Zweiteilung: ohne Laden nur echte GTINs, mit Laden nur Codes, die KEIN weltweiter GTIN sind.
public class ProductBarcodeTests
{
    private const string Gtin = "4006381333931";
    private const string StoreLabel = "2112345000008";   // gültige Prüfziffer, aber Präfix 2x = Waage/Laden

    private static readonly Guid VariantId = Guid.NewGuid();
    private static readonly Guid StoreId = Guid.NewGuid();

    [Fact]
    public void Gtin_WithoutStore_IsAccepted()
    {
        var barcode = new ProductBarcode(VariantId, Gtin, storeId: null);

        Assert.Equal(Gtin, barcode.Code);
        Assert.Null(barcode.StoreId);
    }

    [Fact]
    public void EmptyVariant_Throws() =>
        Assert.Throws<ArgumentException>(() => new ProductBarcode(Guid.Empty, Gtin, null));

    [Fact]
    public void Upc_IsStoredAsEan13_SoLookupFindsBothForms()
    {
        var barcode = new ProductBarcode(VariantId, "036000291452", null);

        Assert.Equal("0036000291452", barcode.Code);
    }

    [Fact]
    public void Gtin_WithWrongCheckDigit_Throws() =>
        Assert.Throws<ArgumentException>(() => new ProductBarcode(VariantId, "4006381333932", null));

    [Fact]
    public void Gtin_WithStore_Throws()
    {
        // Sonst gäbe es denselben Artikel einmal global und einmal pro Laden, und der Lookup wäre mehrdeutig.
        var ex = Assert.Throws<ArgumentException>(() => new ProductBarcode(VariantId, Gtin, StoreId));
        Assert.Contains("ohne Laden", ex.Message);
    }

    [Fact]
    public void StoreLabel_WithoutStore_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => new ProductBarcode(VariantId, StoreLabel, null));
        Assert.Contains("mit Laden", ex.Message);
    }

    [Theory]
    [InlineData(StoreLabel)]          // Präfix 2x
    [InlineData("REWE-KAESE-17")]     // Code128 mit Buchstaben
    [InlineData("4006381333932")]     // 13 Ziffern, aber kein gültiger GTIN → darf interner Code sein
    public void StoreCode_WithStore_IsAccepted(string code)
    {
        var barcode = new ProductBarcode(VariantId, code, StoreId);

        Assert.Equal(StoreId, barcode.StoreId);
    }

    [Fact]
    public void Code_TooLong_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductBarcode(VariantId, new string('X', ProductBarcode.MaxCodeLength + 1), StoreId));
}
