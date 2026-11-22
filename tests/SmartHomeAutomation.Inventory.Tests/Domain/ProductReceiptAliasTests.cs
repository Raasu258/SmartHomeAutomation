using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class ProductReceiptAliasTests
{
    private static readonly Guid StoreId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();

    // Bon-PDF und OCR liefern denselben Artikel mal mit einem, mal mit zwei Leerzeichen.
    [Fact]
    public void Text_IsStoredNormalized_SoSpacingAndCaseDoNotMatter()
    {
        var alias = new ProductReceiptAlias(StoreId, "  Sprite   EW2L ", ProductId);

        Assert.Equal("SPRITE EW2L", alias.Text);
        Assert.Equal(alias.Text, ProductReceiptAlias.Normalize("SPRITE  EW2L"));
    }

    [Fact]
    public void ChangeProduct_KeepsStoreAndText()
    {
        var alias = new ProductReceiptAlias(StoreId, "TOFFIFEE", ProductId);
        var other = Guid.NewGuid();

        alias.ChangeProduct(other);

        Assert.Equal((StoreId, "TOFFIFEE", other), (alias.StoreId, alias.Text, alias.ProductId));
    }

    [Fact]
    public void EmptyStoreOrProduct_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new ProductReceiptAlias(Guid.Empty, "TOFFIFEE", ProductId));
        Assert.Throws<ArgumentException>(() => new ProductReceiptAlias(StoreId, "TOFFIFEE", Guid.Empty));
        Assert.ThrowsAny<ArgumentException>(() => new ProductReceiptAlias(StoreId, "   ", ProductId));
    }

    [Fact]
    public void TooLongText_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductReceiptAlias(StoreId, new string('X', ProductReceiptAlias.MaxTextLength + 1), ProductId));
    }
}
