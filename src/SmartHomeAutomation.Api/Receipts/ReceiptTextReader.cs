using NetVips;
using RapidOcrNet;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace SmartHomeAutomation.Api.Receipts;

// Liest die gedruckten Zeilen aus einem Kassenzettel-Foto oder -PDF. Was die Zeilen bedeuten, weiß ReceiptParser.
// Die Texterkennung (RapidOcr, PaddleOCR-Modelle im NuGet-Paket) läuft komplett lokal, kein Bild verlässt den Server.
internal sealed class ReceiptTextReader : IDisposable
{
    public const long MaxUploadBytes = 15 * 1024 * 1024;
    private const long MaxPixels = 50_000_000;   // wie ImageProcessor

    // ImgResize = 0: Die kurze Seite bestimmt die Auflösung. Die Voreinstellung verkleinert die LANGE Seite auf
    // 1024 px, auf einem langen Bon wäre die Schrift danach nicht mehr lesbar.
    private static readonly RapidOcrOptions OcrOptions = RapidOcrOptions.Default with { ImgResize = 0 };

    // Die Modelle zu laden dauert etwa eine Sekunde: erst beim ersten Bon und nur einmal (Singleton in Program.cs).
    private readonly Lazy<RapidOcr> _ocr = new(LoadModels);

    public IReadOnlyList<string> ReadRows(byte[] file, string contentType)
    {
        if (file.Length == 0)
            throw new ArgumentException(T("Die Datei ist leer."));
        if (file.Length > MaxUploadBytes)
            throw new ArgumentException(T($"Die Datei ist zu groß (höchstens {MaxUploadBytes / 1024 / 1024} MB)."));

        return contentType switch
        {
            "application/pdf" => ReadPdf(file),
            "image/jpeg" or "image/png" or "image/webp" => ReadPhoto(file),
            _ => throw new ArgumentException(T($"Dateityp '{contentType}' wird nicht unterstützt. Erlaubt sind JPEG, PNG, WebP und PDF."))
        };
    }

    private IReadOnlyList<string> ReadPhoto(byte[] file)
    {
        using var bitmap = DecodeUpright(file);
        var blocks = _ocr.Value.Detect(bitmap, OcrOptions).TextBlocks
            .Where(b => !string.IsNullOrWhiteSpace(b.Text))
            .Select(b =>
            {
                // Vier Ecken im Uhrzeigersinn ab links oben.
                var p = b.BoxPoints;
                return new TextBlock(b.Text,
                    (p[0].X + p[3].X) / 2.0, (p[0].Y + p[3].Y) / 2.0,
                    (p[1].X + p[2].X) / 2.0, (p[1].Y + p[2].Y) / 2.0,
                    Math.Abs(p[3].Y - p[0].Y));
            })
            .ToList();

        return blocks.Count > 0
            ? ReceiptRows.Build(blocks)
            : throw new ArgumentException(T("Kein Text erkannt. Bitte schärfer, heller und möglichst gerade fotografieren."));
    }

    // Digitale Bons (z. B. aus der Rewe-App) enthalten echten Text mit Positionen, da ist keine Erkennung nötig.
    private static IReadOnlyList<string> ReadPdf(byte[] file)
    {
        try
        {
            using var document = PdfDocument.Open(file);
            var rows = document.GetPages()
                .SelectMany(page => ReceiptRows.Build(page.GetWords().Select(ToBlock).ToList()))
                .ToList();

            return rows.Count > 0
                ? rows
                : throw new ArgumentException(T("Im PDF steht kein Text (vermutlich eingescannt). Bitte stattdessen ein Foto hochladen."));
        }
        catch (PdfDocumentFormatException e)
        {
            throw new ArgumentException(T("Das PDF konnte nicht gelesen werden (beschädigt?)."), e);
        }
    }

    // Im PDF wächst Y nach oben, deshalb das Minus. Grundlinie statt Kastenmitte: "g" und "a" sind verschieden hoch,
    // stehen aber auf derselben Linie.
    private static TextBlock ToBlock(Word word)
    {
        var y = -word.Letters[0].StartBaseLine.Y;
        return new TextBlock(word.Text, word.BoundingBox.Left, y, word.BoundingBox.Right, y, word.Letters[0].PointSize);
    }

    // Handyfotos sind oft gedreht gespeichert, die richtige Lage steht nur in den Metadaten (EXIF). Autorot wendet sie an.
    private static SKBitmap DecodeUpright(byte[] file)
    {
        try
        {
            using var image = Image.NewFromBuffer(file);
            if ((long)image.Width * image.Height > MaxPixels)
                throw new ArgumentException(T($"Das Bild ist zu groß (höchstens {MaxPixels / 1_000_000} Megapixel)."));
            using var upright = image.Autorot();
            return SKBitmap.Decode(upright.WriteToBuffer(".png"));
        }
        catch (VipsException e)
        {
            throw new ArgumentException(T("Das Bild konnte nicht gelesen werden (beschädigt oder unvollständig)."), e);
        }
    }

    // Absolute Pfade: Die Voreinstellung sucht die Modelle relativ zum Startverzeichnis des Prozesses.
    // Das klappt im Container, aber nicht aus Rider oder mit "dotnet run".
    private static RapidOcr LoadModels()
    {
        var models = Path.Combine(AppContext.BaseDirectory, "models", "v5");
        var ocr = new RapidOcr();
        ocr.InitModels(
            Path.Combine(models, "ch_PP-OCRv5_mobile_det.onnx"),
            Path.Combine(models, "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
            Path.Combine(models, "latin_PP-OCRv5_rec_mobile_infer.onnx"),
            Path.Combine(models, "ppocrv5_latin_dict.txt"));
        return ocr;
    }

    public void Dispose()
    {
        if (_ocr.IsValueCreated)
            _ocr.Value.Dispose();
    }
}
