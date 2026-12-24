namespace SmartHomeAutomation.Api.Endpoints;

internal static class UploadExtensions
{
    // Größe prüfen, bevor die Datei in den Speicher geladen wird. Gilt für Dateien, die nur gelesen und nicht
    // gespeichert werden (Barcode-Foto, Kassenzettel).
    public static async Task<byte[]> ReadBytesAsync(this IFormFile file, long maxBytes, CancellationToken ct)
    {
        if (file.Length > maxBytes)
            throw new ArgumentException(T($"Die Datei ist zu groß (höchstens {maxBytes / 1024 / 1024} MB)."));

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
