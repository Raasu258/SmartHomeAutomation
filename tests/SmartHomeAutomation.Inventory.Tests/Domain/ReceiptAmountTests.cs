using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class ReceiptAmountTests
{
    [Fact]
    public void WeighedItem_IsConvertedToProductUnit() =>
        Assert.Equal(820m, ReceiptAmount.Suggest("BANANE", 0.82m, MeasuringUnit.Kilogram, MeasuringUnit.Gram, null));

    [Fact]
    public void Pieces_AreMultipliedWithSizeFromText() =>
        Assert.Equal(4000m, ReceiptAmount.Suggest("SPRITE 2L", 2, MeasuringUnit.Piece, MeasuringUnit.Milliliter, null));

    [Fact]
    public void KnownPackageSize_BeatsText() =>
        Assert.Equal(750m, ReceiptAmount.Suggest("KAFFEE 1KG", 3, MeasuringUnit.Piece, MeasuringUnit.Gram, packageSize: 250));

    // Der alte Fehler: "1 Stück" wurde als "1 Gramm" eingelagert.
    [Theory]
    [InlineData("HAFERFLOCKEN")]
    [InlineData("TOFFIFEE 15ER")]
    [InlineData("SPRITE 2L")]       // Liter hilft bei einem Gramm-Produkt nicht
    public void PiecesWithoutUsableSize_NeedUserInput(string text) =>
        Assert.Null(ReceiptAmount.Suggest(text, 1, MeasuringUnit.Piece, MeasuringUnit.Gram, null));

    [Theory]
    [InlineData("SPRITE 2L", "Sprite", MeasuringUnit.Liter)]
    [InlineData("GOUDA JUNG 400 G", "Gouda Jung", MeasuringUnit.Gram)]
    [InlineData("TOFFIFEE 15ER", "Toffifee", MeasuringUnit.Piece)]
    [InlineData("BROKKOLI", "Brokkoli", MeasuringUnit.Piece)]
    public void NewProduct_GetsReadableNameAndUnit(string text, string name, MeasuringUnit unit)
    {
        Assert.Equal(name, ReceiptAmount.SuggestName(text));
        Assert.Equal(unit, ReceiptAmount.SuggestUnit(text, MeasuringUnit.Piece));
    }
}
