namespace SmartHomeAutomation.SharedKernel.Images;

// Ein Bild in zwei Größen. Jedes Modul speichert seine Bilder in einer eigenen Tabelle "Images" im eigenen Schema,
// die Klasse ist nur geteilt, damit sie nicht doppelt existiert.
// Wird nie geändert: Neues Bild = neue Zeile mit neuer Id. Deshalb darf der Browser es unter seiner URL ewig cachen.
public sealed class StoredImage
{
    public const int MaxContentTypeLength = 50;

    // Obergrenzen nach der Verarbeitung (WebP, 1280 px bzw. 256 px). Schützt die DB vor Ausreißern.
    public const int MaxDataBytes = 2 * 1024 * 1024;
    public const int MaxThumbnailBytes = 256 * 1024;

    public Guid Id { get; private set; }
    public string ContentType { get; private set; } = null!;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[] Data { get; private set; } = null!;
    public byte[] Thumbnail { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    private StoredImage() { }  // für EF Core

    public StoredImage(ProcessedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentException.ThrowIfNullOrWhiteSpace(image.ContentType, nameof(image.ContentType));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(image.ContentType.Length, MaxContentTypeLength, nameof(image.ContentType));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(image.Width, nameof(image.Width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(image.Height, nameof(image.Height));
        ThrowIfInvalidBytes(image.Data, MaxDataBytes, nameof(image.Data));
        ThrowIfInvalidBytes(image.Thumbnail, MaxThumbnailBytes, nameof(image.Thumbnail));

        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        ContentType = image.ContentType;
        Width = image.Width;
        Height = image.Height;
        Data = image.Data;
        Thumbnail = image.Thumbnail;
    }

    private static void ThrowIfInvalidBytes(byte[]? bytes, int max, string paramName)
    {
        ArgumentNullException.ThrowIfNull(bytes, paramName);
        if (bytes.Length == 0)
            throw new ArgumentException(T("Bilddaten dürfen nicht leer sein."), paramName);
        if (bytes.Length > max)
            throw new ArgumentException(T($"Bild zu groß ({bytes.Length / 1024} KB, höchstens {max / 1024} KB)."), paramName);
    }
}
