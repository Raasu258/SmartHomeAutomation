using NetVips;
using SmartHomeAutomation.Api.Images;

namespace SmartHomeAutomation.Api.Tests.Images;

// Die Testbilder erzeugt libvips selbst. So braucht das Repo keine Bilddateien.
public class ImageProcessorTests
{
    private readonly ImageProcessor _processor = new();

    [Fact]
    public void Process_LargeJpeg_ShrinksToMaxSizeAndSquareThumbnail()
    {
        var result = _processor.Process(Jpeg(3000, 2000));

        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal((1280, 853), (result.Width, result.Height));   // Seitenverhältnis bleibt
        AssertWebp(result.Data, 1280, 853);
        AssertWebp(result.Thumbnail, 256, 256);                     // quadratisch zugeschnitten
    }

    [Fact]
    public void Process_SmallImage_IsNotUpscaled()
    {
        var result = _processor.Process(Png(300, 200));

        Assert.Equal((300, 200), (result.Width, result.Height));
    }

    // Handys speichern Hochkant-Fotos oft quer und schreiben nur "bitte drehen" in die EXIF-Daten.
    // Da wir EXIF wegwerfen, muss das Drehen vorher passieren, sonst liegt das Bild auf der Seite.
    [Fact]
    public void Process_ExifOrientation_IsAppliedBeforeMetadataIsRemoved()
    {
        var input = Jpeg(400, 200, orientation: 6);   // 6 = um 90° im Uhrzeigersinn drehen

        var result = _processor.Process(input);

        Assert.Equal((200, 400), (result.Width, result.Height));
    }

    [Fact]
    public void Process_RemovesMetadata()
    {
        var result = _processor.Process(Jpeg(400, 200, orientation: 6));

        using var output = Image.NewFromBuffer(result.Data);
        Assert.DoesNotContain("exif-data", output.GetFields());
    }

    [Fact]
    public void Process_NotAnImage_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => _processor.Process("Hallo Welt"u8.ToArray()));
        Assert.Contains("Unbekanntes Bildformat", ex.Message);
    }

    // libvips könnte TIFF lesen, wir lassen es trotzdem nicht zu: Je weniger Formate, desto weniger Angriffsfläche.
    [Fact]
    public void Process_FormatNotOnAllowList_Throws()
    {
        using var image = Image.Black(10, 10);
        var tiff = image.TiffsaveBuffer();

        Assert.Throws<ArgumentException>(() => _processor.Process(tiff));
    }

    [Fact]
    public void Process_TruncatedFile_Throws()
    {
        var jpeg = Jpeg(800, 600);
        var truncated = jpeg[..(jpeg.Length / 2)];

        var ex = Assert.Throws<ArgumentException>(() => _processor.Process(truncated));
        Assert.Contains("nicht gelesen", ex.Message);
    }

    [Fact]
    public void Process_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => _processor.Process([]));

    // Schutz vor "Dekompressionsbomben": Die Datei ist klein, das dekodierte Bild wäre riesig.
    [Fact]
    public void Process_TooManyPixels_IsRejectedBeforeDecoding()
    {
        var input = Png(10_000, 6_000);   // 60 Megapixel, als einfarbige PNG nur ein paar KB

        var ex = Assert.Throws<ArgumentException>(() => _processor.Process(input));
        Assert.Contains("Megapixel", ex.Message);
    }

    private static byte[] Jpeg(int width, int height, int? orientation = null)
    {
        using var image = Colourful(width, height);
        if (orientation is null)
            return image.JpegsaveBuffer();

        // Ein frisch erzeugtes Bild hat noch kein Feld "orientation", deshalb mit Typ anlegen.
        using var withExif = image.Mutate(m => m.Set(GValue.GIntType, "orientation", orientation.Value));
        return withExif.JpegsaveBuffer();
    }

    private static byte[] Png(int width, int height)
    {
        using var image = Image.Black(width, height);
        return image.PngsaveBuffer();
    }

    // Ein Farbverlauf statt Schwarz, damit der JPEG-Encoder etwas zu tun hat.
    private static Image Colourful(int width, int height)
    {
        using var x = Image.Xyz(width, height);
        using var scaled = x * 0.1;
        return scaled.Cast(Enums.BandFormat.Uchar);
    }

    private static void AssertWebp(byte[] bytes, int width, int height)
    {
        Assert.Equal("VipsForeignLoadWebpBuffer", Image.FindLoadBuffer(bytes));
        using var image = Image.NewFromBuffer(bytes);
        Assert.Equal((width, height), (image.Width, image.Height));
    }
}
