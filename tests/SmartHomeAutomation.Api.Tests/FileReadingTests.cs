using SmartHomeAutomation.Api.Barcodes;
using SmartHomeAutomation.Api.Receipts;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Api.Tests;

// Die ganze Kette mit schief liegenden Bildern (nachgestellt, keine echten Belege). Langsamer als die anderen Tests,
// dafür fallen hier Fehler auf, die kein Unit-Test sieht, z. B. nicht gefundene OCR-Modelle.
public class FileReadingTests
{
    [Fact]
    public void TiltedReceiptPhoto_IsReadCompletely()
    {
        var rows = new ReceiptTextReader().ReadRows(Load("receipt-tilted.jpg"), "image/jpeg");
        var items = ReceiptParser.Parse(rows);

        Assert.Equal("Rewe", ReceiptStoreDetector.Detect(rows, [])?.Name);
        Assert.Contains(new ReceiptItem("TOFFIFEE 15ER", 8.88m, 8), items);
        Assert.Contains(items, i => i is { Text: "BANANEN", Quantity: 0.82m, Unit: MeasuringUnit.Kilogram });
        Assert.All(items, i => Assert.NotNull(i.Price));
    }

    // eBon aus der Supermarkt-App. Der Text steckt direkt in der Datei, Texterkennung ist nicht nötig.
    [Fact]
    public void PdfReceipt_IsReadCompletely()
    {
        var rows = new ReceiptTextReader().ReadRows(Load("receipt.pdf"), "application/pdf");

        Assert.Equal(
            [
                new ReceiptItem("TOFFIFEE 15ER", 8.88m, 8),
                new ReceiptItem("SPRITE EW2L", 4.58m, 2),
                new ReceiptItem("BANANE", 1.22m, 0.82m, MeasuringUnit.Kilogram),
            ],
            ReceiptParser.Parse(rows));
    }

    [Fact]
    public void TiltedBarcodePhoto_IsRead() =>
        Assert.Equal(["4008400402222"], new BarcodePhotoReader().Read(Load("barcode-tilted.jpg")));

    [Fact]
    public void PhotoWithoutBarcode_IsEmpty() =>
        Assert.Empty(new BarcodePhotoReader().Read(Load("receipt-tilted.jpg")));

    [Fact]
    public void BrokenFile_IsInvalidInput() =>
        Assert.Throws<ArgumentException>(() => new BarcodePhotoReader().Read([1, 2, 3]));

    private static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Testdata", name));
}
