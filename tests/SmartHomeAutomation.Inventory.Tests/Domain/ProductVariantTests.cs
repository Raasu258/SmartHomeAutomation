using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class ProductVariantTests
{
    private static readonly Guid ProductId = Guid.NewGuid();

    [Fact]
    public void NewVariant_TrimsNameAndBrand()
    {
        var variant = new ProductVariant(ProductId, "  15er ", 125, "  Ferrero ");

        Assert.Equal(("15er", 125m, "Ferrero"), (variant.Name, variant.PackageSize, variant.Brand));
    }

    [Fact]
    public void EmptyProductOrName_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ProductVariant(Guid.Empty, "15er", null, null));
        Assert.ThrowsAny<ArgumentException>(() => new ProductVariant(ProductId, "   ", null, null));
    }

    [Fact]
    public void Name_TooLong_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductVariant(ProductId, new string('X', ProductVariant.MaxNameLength + 1), null, null));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PackageSize_NotPositive_Throws(decimal size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProductVariant(ProductId, "15er", size, null));

    [Fact]
    public void PackageSize_MoreThanThreeDecimals_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProductVariant(ProductId, "15er", 0.0004m, null));

    [Fact]
    public void ChangeDetails_TreatsBlankBrandAsNull()
    {
        var variant = new ProductVariant(ProductId, "Passata", null, "Mutti");

        variant.ChangeDetails(250, "   ");

        Assert.Equal((250m, (string?)null), (variant.PackageSize, variant.Brand));
    }

    // Umhängen ändert nur das Produkt. Name, Größe und Marke bleiben, die Einheit rechnet der Service um.
    [Fact]
    public void MoveTo_KeepsNameAndDetails()
    {
        var variant = new ProductVariant(ProductId, "TOFFIFEE 15ER", 125, null);
        var other = Guid.NewGuid();

        variant.MoveTo(other);

        Assert.Equal((other, "TOFFIFEE 15ER", 125m), (variant.ProductId, variant.Name, variant.PackageSize));
        Assert.Throws<ArgumentException>(() => variant.MoveTo(Guid.Empty));
    }

    // Packungsgröße steht in der DefaultUnit des Produkts. Ändert die sich, muss die Zahl mitwandern.
    [Theory]
    [InlineData(MeasuringUnit.Gram, MeasuringUnit.Kilogram, "500", "0.5")]
    [InlineData(MeasuringUnit.Liter, MeasuringUnit.Milliliter, "1.5", "1500")]
    [InlineData(MeasuringUnit.Gram, MeasuringUnit.Gram, "500", "500")]
    public void ConvertPackageSize_Convertible(MeasuringUnit from, MeasuringUnit to, string before, string after)
    {
        var variant = new ProductVariant(ProductId, "Packung", Dec(before), null);

        variant.ConvertPackageSize(from, to);

        Assert.Equal(Dec(after), variant.PackageSize);
    }

    [Fact]
    public void ConvertPackageSize_NotConvertible_ClearsIt()
    {
        // 500 g → Stück: Eine falsche Zahl wäre schlimmer als keine.
        var variant = new ProductVariant(ProductId, "Packung", 500, null);

        variant.ConvertPackageSize(MeasuringUnit.Gram, MeasuringUnit.Piece);

        Assert.Null(variant.PackageSize);
    }

    [Fact]
    public void ConvertPackageSize_RoundsToZero_ClearsIt()
    {
        var variant = new ProductVariant(ProductId, "Packung", 0.4m, null);

        variant.ConvertPackageSize(MeasuringUnit.Gram, MeasuringUnit.Kilogram);   // 0,0004 kg

        Assert.Null(variant.PackageSize);
    }

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
