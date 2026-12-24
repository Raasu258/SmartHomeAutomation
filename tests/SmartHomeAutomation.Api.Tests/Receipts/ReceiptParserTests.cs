using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Tests.Receipts;

public class ReceiptParserTests
{
    // Echter Rewe-eBon (PDF), gekürzt. Die Menge steht UNTER dem Artikel.
    private const string Rewe = """
          REWE Sophie Walther oHG
        Europakreuzung 1a
        99867 Gotha
        EUR
        TOFFIFEE 15ER                    8,88 B
        8 Stk x    1,11
        TOFFIFEE                         2,49 B
        SPRITE  EW2L                     4,58 A
        2 Stk x    2,29
        PFAND 0,25 EURO                  0,50 A *
        2 Stk x    0,25
        BANANE                           1,22 B
        0,820 kg x   1,49 EUR/kg
        --------------------------------------
        SUMME                    EUR     45,44
        Geg. VISA                EUR     45,44
        A=  19,0%     20,43     3,88     24,31
        """;

    // Echter Aldi-Bon (Foto). Die Menge steht ÜBER dem Artikel, hinter dem Preis fehlt der Steuerbuchstabe.
    private const string Aldi = """
        ALDI
        Oststraße 56, 99867 Gotha
        2 x 2,99 €
        OBSTMIX IM BECHER          5,98
        BEETPFLANZEN TON IN TO     2,00
        1,424 kg x 1,19 €/kg
        BANANEN                    1,69
        3 x 1,99 €
        OBST- U. GEMUESEDUENGER    5,97
        BROKKOLI                   0,99
        ZU ZAHLEN                 74,49
        """;

    [Fact]
    public void Rewe_QuantityBelongsToItemAbove_WithoutPfandAndFooter()
    {
        Assert.Equal(
            [
                new ReceiptItem("TOFFIFEE 15ER", 8.88m, 8),
                new ReceiptItem("TOFFIFEE", 2.49m),
                new ReceiptItem("SPRITE  EW2L", 4.58m, 2),
                new ReceiptItem("BANANE", 1.22m, 0.82m, MeasuringUnit.Kilogram),
            ],
            Parse(Rewe));
    }

    [Fact]
    public void Aldi_QuantityBelongsToItemBelow()
    {
        Assert.Equal(
            [
                new ReceiptItem("OBSTMIX IM BECHER", 5.98m, 2),
                new ReceiptItem("BEETPFLANZEN TON IN TO", 2.00m),
                new ReceiptItem("BANANEN", 1.69m, 1.424m, MeasuringUnit.Kilogram),
                new ReceiptItem("OBST- U. GEMUESEDUENGER", 5.97m, 3),
                new ReceiptItem("BROKKOLI", 0.99m),
            ],
            Parse(Aldi));
    }

    // Lieber "1 Stück" als eine Menge, die nachweislich nicht zum Preis passt.
    [Fact]
    public void QuantityThatFitsNoPrice_IsIgnored()
    {
        Assert.Equal([new ReceiptItem("BUTTER", 2.29m)], Parse("""
            BUTTER          2,29 B
            3 Stk x         9,99
            SUMME           2,29
            """));
    }

    [Fact]
    public void Discount_IsNotAnItem()
    {
        Assert.Equal([new ReceiptItem("BUTTER", 2.29m)], Parse("""
            BUTTER          2,29 B
            RABATT 10%     -0,23 B
            SUMME           2,06
            """));
    }

    [Fact]
    public void UnreadableLineBetweenItems_IsKeptWithoutPrice()
    {
        Assert.Equal([new ReceiptItem("BUTTER", 2.29m), new ReceiptItem("M1LCH 3,5%", null)], Parse("""
            BUTTER          2,29 B
            M1LCH 3,5%
            SUMME           2,29
            """));
    }

    // Typische Lesefehler der Texterkennung.
    [Theory]
    [InlineData("0,820 kg x : 1,49 EUR/kg")]
    [InlineData("0, 820 kg x 1, 49")]
    public void OcrNoiseInQuantityLine_IsTolerated(string quantityLine)
    {
        Assert.Equal(0.82m, Parse($"BANANE 1,22 B\n{quantityLine}\nSUMME 1,22").Single().Quantity);
    }

    [Fact]
    public void TextWithoutItems_IsEmpty()
    {
        Assert.Empty(Parse("Danke für Ihren Einkauf"));
        Assert.Empty(ReceiptParser.Parse([]));
    }

    private static IReadOnlyList<ReceiptItem> Parse(string text) => ReceiptParser.Parse(text.Split('\n'));
}
