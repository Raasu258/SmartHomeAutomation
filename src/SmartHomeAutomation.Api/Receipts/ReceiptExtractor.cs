using Microsoft.Extensions.Options;
using Tesseract;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace SmartHomeAutomation.Api.Receipts;

// Liest Text aus einem hochgeladenen Kassenzettel. Nichts davon wird gespeichert -- nur das Ergebnis
// geht als Vorschlag ans UI, gebucht wird erst, wenn der Nutzer jede Zeile im Dialog bestätigt.
// Zustandslos und threadsicher (wie ImageProcessor): Jeder Aufruf baut sich seine eigene TesseractEngine,
// die selbst nicht nebenläufig nutzbar ist.
internal sealed class ReceiptExtractor(IOptions<ReceiptOcrOptions> options)
{
    public const long MaxUploadBytes = 15 * 1024 * 1024;
    private static readonly HashSet<string> SupportedImageTypes = ["image/jpeg", "image/png", "image/webp"];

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

    private string RunOcr(byte[] bytes)
    {
        using var engine = new TesseractEngine(options.Value.TessDataPath, "deu", EngineMode.Default);
        using var image = Pix.LoadFromMemory(bytes);
        using var page = engine.Process(image);
        return page.GetText();
    }
}
