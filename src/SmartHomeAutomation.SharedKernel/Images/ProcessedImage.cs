namespace SmartHomeAutomation.SharedKernel.Images;

// Ergebnis der Bildverarbeitung in der Api: verkleinert, ohne Metadaten, fertig zum Speichern.
// Die Module bekommen nur fertige Bytes und müssen keine Bildbibliothek kennen.
public sealed record ProcessedImage(string ContentType, int Width, int Height, byte[] Data, byte[] Thumbnail);
