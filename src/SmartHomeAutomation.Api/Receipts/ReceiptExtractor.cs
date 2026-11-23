using NetVips;
using RapidOcrNet;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace SmartHomeAutomation.Api.Receipts;

// Liest Text aus einem hochgeladenen Kassenzettel. Nichts davon wird gespeichert -- nur das Ergebnis
// geht als Vorschlag ans UI, gebucht wird erst, wenn der Nutzer jede Zeile im Dialog bestätigt.
// RapidOcr (PaddleOCR-Modelle über ONNX Runtime, NuGet "RapidOcrNet") lädt beim ersten InitModels() die
// Modelle -- das dauert, deshalb genau eine Instanz für die ganze Laufzeit (Program.cs registriert diese
// Klasse als Singleton), anders als vorher bei Tesseract, wo jeder Aufruf seine eigene Engine gebaut hat.
// ONNX Runtime-Sessions sind für parallele Run()-Aufrufe threadsicher, mehrere gleichzeitige Scans sind
// also unproblematisch.
internal sealed class ReceiptExtractor : IDisposable
{
    public const long MaxUploadBytes = 15 * 1024 * 1024;
    private static readonly HashSet<string> SupportedImageTypes = ["image/jpeg", "image/png", "image/webp"];

    private readonly RapidOcr _ocr = new();

    public ReceiptExtractor()
    {
        // Bündelt das mehrsprachige PP-OCRv5-"latin"-Erkennungsmodell (deckt u. a. Deutsch inkl.
        // Umlaute/ß ab) direkt im NuGet-Paket -- kein separater Modell-Download wie bei Tesseracts
        // Sprachdaten nötig.
        _ocr.InitModels();
    }

    // Source: "pdf-text" oder "ocr", siehe ReceiptExtractResultDto.
    public (ParsedReceipt Receipt, string Source) Extract(byte[] bytes, string contentType)
    {
        if (bytes.Length == 0)
            throw new ArgumentException("Die Datei ist leer.");

        var (text, source) = contentType switch
        {
            "application/pdf" => (ExtractPdfText(bytes), "pdf-text"),
            _ when SupportedImageTypes.Contains(contentType) => (RunOcr(bytes), "ocr"),
            _ => throw new ArgumentException(
                $"Dateityp '{contentType}' wird nicht unterstützt. Foto (JPEG/PNG/WebP) oder PDF hochladen.")
        };

        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException(source == "pdf-text"
                ? "Im PDF steht kein Text -- vermutlich ein eingescanntes PDF ohne Textebene. Als Foto erneut versuchen."
                : "Kein Text erkannt. Anderes Foto versuchen (schärfer, bessere Beleuchtung, flacher fotografiert).");

        return (ReceiptLineParser.Parse(text), source);
    }

    // Nicht page.Text: Das reiht alle Buchstaben ohne Zeilenumbrüche aneinander, der ganze Bon wäre eine Zeile.
    // ContentOrderTextExtractor setzt die Zeilen anhand der Position auf der Seite wieder zusammen.
    private static string ExtractPdfText(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return string.Join('\n', document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
    }

    // Anders als Tesseract (das Text zeilenweise über die ganze Seitenbreite zusammenfasst) erkennt
    // RapidOcr pro zusammenhängendem Textblock -- auf einem Kassenzettel landen Artikelname und Preis
    // dadurch oft als zwei GETRENNTE Blöcke statt als eine Zeile. Ein Versuch, das hier anhand der
    // BoxPoints (Pixelposition) wieder zu Zeilen zusammenzufassen, ist gescheitert: Kassenzettel-Fotos
    // aus der Hand sind schräg genug fotografiert, dass die rechte Preis-Spalte messbar höher oder tiefer
    // liegt als der linke Name in DERSELBEN gedruckten Zeile -- jeder pixelbasierte Schwellwert hat
    // dadurch entweder benachbarte Zeilen zusammengezogen oder Name/Preis wieder getrennt (an zwei
    // verschiedenen Fotos ausprobiert, beide Male falsch). ReceiptLineParser bekommt deshalb die Blöcke
    // unverändert in RapidOcrs eigener (Lese-)Reihenfolge und flickt Name+Preis dort rein textbasiert
    // zusammen, genau wie es das für Mengenzeilen bereits tut.
    private string RunOcr(byte[] bytes)
    {
        using var bitmap = SKBitmap.Decode(Autorotate(bytes));
        return _ocr.Detect(bitmap, RapidOcrOptions.Default).StrRes;
    }

    // SKBitmap.Decode liest die EXIF-Orientierung nicht automatisch (anders als ImageProcessor, das dafür
    // ThumbnailBuffer nutzt) -- ein im Hochformat aufgenommenes Handyfoto landet dann gedreht bei der
    // Erkennung. Autorot() dreht laut EXIF-Tag richtig herum und entfernt den Tag.
    private static byte[] Autorotate(byte[] bytes)
    {
        using var image = Image.NewFromBuffer(bytes);
        using var upright = image.Autorot();
        return upright.WriteToBuffer(".png");
    }

    public void Dispose() => _ocr.Dispose();
}
