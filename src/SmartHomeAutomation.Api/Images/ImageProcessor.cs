using NetVips;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Api.Images;

// Macht aus einem hochgeladenen Bild zwei kleine WebP-Dateien: eine Ansicht (max. 1280 px) und ein
// quadratisches Vorschaubild (256 px). Liegt in der Api, damit die Module keine Bildbibliothek brauchen.
//
// Hochgeladene Dateien sind fremde Eingaben. Deshalb:
//   - nur bekannte Formate (Prüfung am Inhalt, nicht an Dateiname oder Content-Type),
//   - Pixelgröße prüfen, bevor dekodiert wird (eine 50-KB-PNG kann 100.000 × 100.000 Pixel behaupten),
//   - Metadaten verwerfen (EXIF enthält bei Handyfotos oft GPS-Koordinaten).
internal sealed class ImageProcessor
{
    public const string ContentType = "image/webp";
    public const long MaxUploadBytes = 10 * 1024 * 1024;
    public const int MaxSize = 1280;
    public const int ThumbnailSize = 256;
    private const long MaxPixels = 50_000_000;  // ca. 8000 × 6000, mehr hat kein Handyfoto
    private const int Quality = 80;

    // Wird an den Lader durchgereicht: Abgeschnittene oder kaputte Dateien sind ein Fehler, statt still mit
    // grauen Flächen aufgefüllt zu werden. Der benannte Parameter failOn von ThumbnailBuffer wirkt hier nicht
    // (ausprobiert, siehe Test Process_TruncatedFile_Throws), die Lader-Option schon.
    private const string LoaderOptions = "fail_on=error";

    // Klassennamen der libvips-Lader, die wir zulassen (so liefert sie Image.FindLoadBuffer).
    // GIF: nur das erste Bild einer Animation.
    private static readonly HashSet<string> AllowedLoaders =
        ["VipsForeignLoadJpegBuffer", "VipsForeignLoadPngBuffer", "VipsForeignLoadWebpBuffer", "VipsForeignLoadNsgifBuffer"];

    static ImageProcessor()
    {
        // Sperrt libvips-Lader, die nicht für fremde Dateien gedacht sind (z. B. ImageMagick, MATLAB).
        NetVips.NetVips.BlockUntrusted = true;
        // libvips merkt sich sonst Ergebnisse früherer Operationen. Bei einem Server mit ständig neuen Bildern
        // bringt das nichts und hält nur Speicher fest.
        Cache.Max = 0;
    }

    // ArgumentException → 400 über den DomainExceptionHandler.
    public ProcessedImage Process(byte[] input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length == 0)
            throw new ArgumentException(T("Die Datei ist leer."));
        if (input.Length > MaxUploadBytes)
            throw new ArgumentException(T($"Die Datei ist zu groß (höchstens {MaxUploadBytes / 1024 / 1024} MB)."));

        // Schaut nur auf die ersten Bytes ("Magic Number"), dekodiert noch nichts.
        var loader = Image.FindLoadBuffer(input);
        if (loader is null || !AllowedLoaders.Contains(loader))
            throw new ArgumentException(T("Unbekanntes Bildformat. Erlaubt sind JPEG, PNG, WebP und GIF."));

        try
        {
            // Liest nur den Header. Die Pixel dekodiert libvips erst, wenn sie gebraucht werden.
            using (var header = Image.NewFromBuffer(input, access: Enums.Access.Sequential))
            {
                if ((long)header.Width * header.Height > MaxPixels)
                    throw new ArgumentException(
                        T($"Das Bild ist zu groß ({header.Width} × {header.Height} Pixel, höchstens {MaxPixels / 1_000_000} Megapixel)."));
            }

            // ThumbnailBuffer dreht das Bild laut EXIF-Orientierung richtig herum, bevor die Daten verworfen werden.
            // Size.Down: kleine Bilder bleiben klein, statt hochgerechnet und unscharf zu werden.
            using var full = Image.ThumbnailBuffer(input, MaxSize, LoaderOptions, height: MaxSize, size: Enums.Size.Down);
            // Attention: Schneidet den "interessanten" Bereich aus (Kontraste, Hauttöne), nicht stur die Mitte.
            using var thumbnail = Image.ThumbnailBuffer(input, ThumbnailSize, LoaderOptions, height: ThumbnailSize, crop: Enums.Interesting.Attention);

            return new ProcessedImage(
                ContentType,
                full.Width,
                full.Height,
                full.WebpsaveBuffer(q: Quality, keep: Enums.ForeignKeep.None),
                thumbnail.WebpsaveBuffer(q: Quality, keep: Enums.ForeignKeep.None));
        }
        catch (VipsException e)
        {
            // Kaputte oder abgeschnittene Datei. Fällt oft erst beim Speichern auf, weil libvips die Pixel
            // erst dann dekodiert. Die libvips-Meldung ist technisch, deshalb nur als InnerException.
            throw new ArgumentException(T("Das Bild konnte nicht gelesen werden (beschädigt oder unvollständig)."), e);
        }
    }
}
