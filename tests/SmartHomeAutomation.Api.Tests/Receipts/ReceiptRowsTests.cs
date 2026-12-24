using SmartHomeAutomation.Api.Receipts;

namespace SmartHomeAutomation.Api.Tests.Receipts;

public class ReceiptRowsTests
{
    private const double LineHeight = 40;

    // Der alte Fehler: Bei einem schiefen Foto rutschte jeder Preis eine Zeile weiter.
    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-4)]
    public void ArticleAndPrice_StayTogether_EvenWhenTilted(double degrees)
    {
        var blocks = new List<TextBlock>();
        string[] names = ["TOFFIFEE 15ER", "SCHW. BLAUBEERE", "ENTEISER SPRAY", "WEIZENMEHL 1KG", "BUTTER MILD"];
        for (var row = 0; row < names.Length; row++)
        {
            blocks.Add(Block(names[row], x: 0, width: 400, y: row * LineHeight, degrees));
            blocks.Add(Block($"{row},99", x: 800, width: 90, y: row * LineHeight, degrees));
        }

        Assert.Equal(names.Select((name, row) => $"{name} {row},99"), ReceiptRows.Build(blocks));
    }

    [Fact]
    public void NoBlocks_NoRows() => Assert.Empty(ReceiptRows.Build([]));

    private static TextBlock Block(string text, double x, double width, double y, double degrees)
    {
        var slope = Math.Tan(degrees * Math.PI / 180);
        return new TextBlock(text, x, y + x * slope, x + width, y + (x + width) * slope, Height: 28);
    }
}
