using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Tests.Receipts;

// Text wie ihn ContentOrderTextExtractor aus einem echten Rewe-eBon (PDF) liefert, gekürzt.
public class ReceiptLineParserTests
{
    private const string ReweEbon = """
          REWE Sophie Walther oHG
        Europakreuzung 1a
        99867 Gotha
        Steuer.Nr.: 156/162/37400
        EUR
        TOFFIFEE 15ER                    8,88 B
        8 Stk x    1,11
        TOFFIFEE                         2,49 B
        SPRITE  EW2L                     4,58 A
        2 Stk x    2,29
        PFAND 0,25 EURO                  0,50 A *
        2 Stk x    0,25
        SCHW. BLAUBEERE                  2,49 B
        BANANE                           1,22 B
        0,820 kg x   1,49 EUR/kg
        ENTEISER                         4,98 A
        2 Stk x    2,49
        --------------------------------------
        SUMME                    EUR     45,44
        ======================================
        Geg. VISA                EUR     45,44
        A=  19,0%     20,43     3,88     24,31
        Aktuelles Bonus-Guthaben: 3,31 EUR
        """;

    private readonly ParsedReceipt _receipt = ReceiptLineParser.Parse(ReweEbon);

    [Fact]
    public void Items_AreOneLineEach_WithoutPfandAndFooter()
    {
        Assert.Equal(
            ["TOFFIFEE 15ER", "TOFFIFEE", "SPRITE  EW2L", "SCHW. BLAUBEERE", "BANANE", "ENTEISER"],
            _receipt.Lines.Select(l => l.Description));
    }

    [Fact]
    public void QuantityLine_BelongsToItemAbove()
    {
        var toffifee = _receipt.Lines[0];

        Assert.Equal((8m, MeasuringUnit.Piece, 1.11m, 8.88m), (toffifee.Quantity, toffifee.Unit, toffifee.UnitPrice, toffifee.Price));
    }

    [Fact]
    public void ItemWithoutQuantityLine_IsOnePiece()
    {
        var single = _receipt.Lines[1];

        Assert.Equal((1m, MeasuringUnit.Piece, (decimal?)null), (single.Quantity, single.Unit, single.UnitPrice));
    }

    [Fact]
    public void WeighedItem_IsInKilogram()
    {
        var banana = _receipt.Lines.Single(l => l.Description == "BANANE");

        Assert.Equal((0.82m, MeasuringUnit.Kilogram, 1.49m), (banana.Quantity, banana.Unit, banana.UnitPrice));
    }

    // "2 Stk x 0,25" unter dem Pfand darf nicht bei Sprite landen, sonst hätte Sprite den Pfand-Stückpreis 0,25.
    [Fact]
    public void QuantityOfPfand_IsNotAttachedToPreviousItem()
    {
        var sprite = _receipt.Lines.Single(l => l.Description == "SPRITE  EW2L");

        Assert.Equal(2.29m, sprite.UnitPrice);
    }

    [Fact]
    public void Header_IsEverythingBeforeFirstItem()
    {
        Assert.Equal("REWE Sophie Walther oHG", _receipt.Header[0]);
        Assert.Equal("EUR", _receipt.Header[^1]);
    }

    [Fact]
    public void Discount_IsNotAnItem()
    {
        var receipt = ReceiptLineParser.Parse("""
            BUTTER          2,29 B
            RABATT 10%     -0,23 B
            SUMME           2,06
            """);

        Assert.Equal(["BUTTER"], receipt.Lines.Select(l => l.Description));
    }

    // Zwischen den Artikeln ist eine unlesbare Zeile (OCR) besser sichtbar als still verschluckt.
    [Fact]
    public void UnknownLineBetweenItems_IsKeptWithoutPrice()
    {
        var receipt = ReceiptLineParser.Parse("""
            BUTTER          2,29 B
            M1LCH 3,5%
            SUMME           2,29
            """);

        Assert.Null(receipt.Lines.Single(l => l.Description == "M1LCH 3,5%").Price);
    }
}

// Text wie ihn ein echter Aldi-Kassenzettel (Foto-OCR) liefert: Mengenzeile VOR dem Artikel statt
// danach, kein MwSt-Buchstabe hinter dem Preis. Abgetippt von einem echten Beleg (Zahlen gegengerechnet).
public class ReceiptLineParser_AldiTests
{
    private const string AldiEbon = """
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

    private readonly ParsedReceipt _receipt = ReceiptLineParser.Parse(AldiEbon);

    [Fact]
    public void Items_AreOneLineEach_WithoutFooter()
    {
        Assert.Equal(
            ["OBSTMIX IM BECHER", "BEETPFLANZEN TON IN TO", "BANANEN", "OBST- U. GEMUESEDUENGER", "BROKKOLI"],
            _receipt.Lines.Select(l => l.Description));
    }

    // "2 x 2,99 €" steht VOR "OBSTMIX IM BECHER" (Aldi), nicht danach (Rewe).
    [Fact]
    public void QuantityLine_BelongsToItemBelow()
    {
        var obstmix = _receipt.Lines.Single(l => l.Description == "OBSTMIX IM BECHER");

        Assert.Equal((2m, MeasuringUnit.Piece, 2.99m, 5.98m), (obstmix.Quantity, obstmix.Unit, obstmix.UnitPrice, obstmix.Price));
    }

    [Fact]
    public void ItemWithoutQuantityLine_IsOnePiece()
    {
        var beetpflanzen = _receipt.Lines.Single(l => l.Description == "BEETPFLANZEN TON IN TO");

        Assert.Equal((1m, MeasuringUnit.Piece, (decimal?)null), (beetpflanzen.Quantity, beetpflanzen.Unit, beetpflanzen.UnitPrice));
    }

    [Fact]
    public void WeighedItem_IsInKilogram()
    {
        var bananen = _receipt.Lines.Single(l => l.Description == "BANANEN");

        Assert.Equal((1.424m, MeasuringUnit.Kilogram, 1.19m), (bananen.Quantity, bananen.Unit, bananen.UnitPrice));
    }

    // Die Mengenzeile zwischen zwei Artikeln ("BANANEN" davor, "OBST- U. GEMUESEDUENGER" danach) darf
    // nicht beim falschen (vorherigen) Artikel landen.
    [Fact]
    public void QuantityLine_DoesNotLeakToPreviousItem()
    {
        var bananen = _receipt.Lines.Single(l => l.Description == "BANANEN");

        Assert.Equal(1.19m, bananen.UnitPrice);
        Assert.NotEqual(1.99m, bananen.UnitPrice);
    }
}
