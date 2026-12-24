namespace SmartHomeAutomation.Api.Receipts;

// Ein Stück erkannter Text mit seiner Position auf dem Bon, egal ob aus einem Foto (OCR) oder einem PDF.
// Left/Right sind die Mitten der linken und rechten Kante. Bei einem schief fotografierten Bon haben sie
// verschiedene Y-Werte, daraus berechnet ReceiptRows die Neigung. Y wächst nach unten (wie bei Bildern).
internal readonly record struct TextBlock(string Text, double LeftX, double LeftY, double RightX, double RightY, double Height)
{
    public double Width => RightX - LeftX;
    public double CenterX => (LeftX + RightX) / 2;
    public double CenterY => (LeftY + RightY) / 2;
}
