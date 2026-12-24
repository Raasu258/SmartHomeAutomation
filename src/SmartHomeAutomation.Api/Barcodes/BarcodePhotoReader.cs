using NetVips;
using ZXing;
using ZXing.Common;

namespace SmartHomeAutomation.Api.Barcodes;

// Findet Barcodes auf einem Foto. Bewusst auf dem Server statt live im Browser: Den Kamera-Zugriff aus JavaScript
// erlauben Browser nur über HTTPS, im Heimnetz läuft die App aber über http://<IP>. Ein Foto über den
// normalen Datei-Upload geht dagegen auf jedem Handy.
internal sealed class BarcodePhotoReader
{
    public const long MaxUploadBytes = 10 * 1024 * 1024;
    private const int MaxSize = 1600;   // genug für die Striche, und das Suchen bleibt schnell

    private static readonly DecodingOptions Options = new()
    {
        TryHarder = true,   // auch gedrehte Codes
        PossibleFormats = [BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A, BarcodeFormat.CODE_128],
    };

    public IReadOnlyList<string> Read(byte[] photo)
    {
        if (photo.Length == 0)
            throw new ArgumentException(T("Die Datei ist leer."));
        if (photo.Length > MaxUploadBytes)
            throw new ArgumentException(T($"Die Datei ist zu groß (höchstens {MaxUploadBytes / 1024 / 1024} MB)."));

        var (pixels, width, height) = ToGrayscale(photo);
        var source = new RGBLuminanceSource(pixels, width, height, RGBLuminanceSource.BitmapFormat.Gray8);
        var results = new BarcodeReaderGeneric { AutoRotate = true, Options = Options }.DecodeMultiple(source);

        return results?.Select(r => r.Text).Distinct().ToList() ?? [];
    }

    // ZXing braucht nur Helligkeiten, ein Byte pro Pixel. ThumbnailBuffer verkleinert und dreht laut EXIF richtig herum.
    private static (byte[] Pixels, int Width, int Height) ToGrayscale(byte[] photo)
    {
        try
        {
            using var small = Image.ThumbnailBuffer(photo, MaxSize, height: MaxSize, size: Enums.Size.Down);
            using var opaque = small.HasAlpha() ? small.Flatten(background: [255, 255, 255]) : small.Copy();
            using var gray = opaque.Colourspace(Enums.Interpretation.Bw).Cast(Enums.BandFormat.Uchar);
            return (gray.WriteToMemory<byte>(), gray.Width, gray.Height);
        }
        catch (VipsException e)
        {
            throw new ArgumentException(T("Das Bild konnte nicht gelesen werden (beschädigt oder unbekanntes Format)."), e);
        }
    }
}
