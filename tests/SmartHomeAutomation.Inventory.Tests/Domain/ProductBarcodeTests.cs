using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

// Die Zweiteilung: ohne Laden nur echte GTINs, mit Laden nur Codes, die KEIN weltweiter GTIN sind.
public class ProductBarcodeTests
{
    private const string Gtin = "4006381333931";
    private const string StoreLabel = "2112345000008";   // gültige Prüfziffer, aber Präfix 2x = Waage/Laden

    private static readonly Guid ProductId = Guid.NewGuid();
    private static readonly Guid StoreId = Guid.NewGuid();

    [Fact]
    public void Gtin_WithoutStore_IsAccepted()
    {
        var barcode = new ProductBarcode(ProductId, Gtin, storeId: null, packageSize: 500, brand: "Stabilo");

        Assert.Equal(Gtin, barcode.Code);
        Assert.Null(barcode.StoreId);
        Assert.Equal(500, barcode.PackageSize);
    }

    [Fact]
    public void Upc_IsStoredAsEan13_SoLookupFindsBothForms()
    {
        var barcode = new ProductBarcode(ProductId, "036000291452", null, null, null);

        Assert.Equal("0036000291452", barcode.Code);
    }

    [Fact]
    public void Gtin_WithWrongCheckDigit_Throws() =>
        Assert.Throws<ArgumentException>(() => new ProductBarcode(ProductId, "4006381333932", null, null, null));

    [Fact]
    public void Gtin_WithStore_Throws()
    {
        // Sonst gäbe es denselben Artikel einmal global und einmal pro Laden, und der Lookup wäre mehrdeutig.
        var ex = Assert.Throws<ArgumentException>(() => new ProductBarcode(ProductId, Gtin, StoreId, null, null));
        Assert.Contains("ohne Laden", ex.Message);
    }

    [Fact]
    public void StoreLabel_WithoutStore_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => new ProductBarcode(ProductId, StoreLabel, null, null, null));
        Assert.Contains("mit Laden", ex.Message);
    }

    [Theory]
    [InlineData(StoreLabel)]          // Präfix 2x
    [InlineData("REWE-KAESE-17")]     // Code128 mit Buchstaben
    [InlineData("4006381333932")]     // 13 Ziffern, aber kein gültiger GTIN → darf interner Code sein
    public void StoreCode_WithStore_IsAccepted(string code)
    {
        var barcode = new ProductBarcode(ProductId, code, StoreId, null, null);

        Assert.Equal(StoreId, barcode.StoreId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PackageSize_NotPositive_Throws(decimal size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProductBarcode(ProductId, Gtin, null, size, null));

    [Fact]
    public void PackageSize_MoreThanThreeDecimals_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProductBarcode(ProductId, Gtin, null, 0.0004m, null));

    // Packungsgröße steht in der DefaultUnit des Produkts. Ändert die sich, muss die Zahl mitwandern.
    [Theory]
    [InlineData(MeasuringUnit.Gram, MeasuringUnit.Kilogram, "500", "0.5")]
    [InlineData(MeasuringUnit.Liter, MeasuringUnit.Milliliter, "1.5", "1500")]
    [InlineData(MeasuringUnit.Gram, MeasuringUnit.Gram, "500", "500")]
    public void ConvertPackageSize_Convertible(MeasuringUnit from, MeasuringUnit to, string before, string after)
    {
        var barcode = new ProductBarcode(ProductId, Gtin, null, Dec(before), null);

        barcode.ConvertPackageSize(from, to);

        Assert.Equal(Dec(after), barcode.PackageSize);
    }

    [Fact]
    public void ConvertPackageSize_NotConvertible_ClearsIt()
    {
        // 500 g → Stück: Eine falsche Zahl wäre schlimmer als keine.
        var barcode = new ProductBarcode(ProductId, Gtin, null, 500, null);

        barcode.ConvertPackageSize(MeasuringUnit.Gram, MeasuringUnit.Piece);

        Assert.Null(barcode.PackageSize);
    }

    [Fact]
    public void ConvertPackageSize_RoundsToZero_ClearsIt()
    {
        var barcode = new ProductBarcode(ProductId, Gtin, null, 0.4m, null);

        barcode.ConvertPackageSize(MeasuringUnit.Gram, MeasuringUnit.Kilogram);   // 0,0004 kg

        Assert.Null(barcode.PackageSize);
    }

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void ChangeDetails_TrimsBrand_AndTreatsBlankAsNull()
    {
        var barcode = new ProductBarcode(ProductId, Gtin, null, null, "  Mutti ");
        Assert.Equal("Mutti", barcode.Brand);

        barcode.ChangeDetails(250, "   ");

        Assert.Null(barcode.Brand);
        Assert.Equal(250, barcode.PackageSize);
    }

    [Fact]
    public void Code_TooLong_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductBarcode(ProductId, new string('X', ProductBarcode.MaxCodeLength + 1), StoreId, null, null));
}
