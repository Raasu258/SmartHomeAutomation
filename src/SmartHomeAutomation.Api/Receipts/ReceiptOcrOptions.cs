namespace SmartHomeAutomation.Api.Receipts;

public sealed class ReceiptOcrOptions
{
    // Wo die Tesseract-Sprachdaten liegen (deu.traineddata). So installiert apt sie auf Debian/Ubuntu
    // (Basis-Image der Api, siehe Dockerfile) -- kann je nach Tesseract-Version abweichen, dann hier
    // oder über appsettings/Umgebungsvariable "Ocr__TessDataPath" überschreiben.
    public string TessDataPath { get; set; } = "/usr/share/tesseract-ocr/5/tessdata";
}
