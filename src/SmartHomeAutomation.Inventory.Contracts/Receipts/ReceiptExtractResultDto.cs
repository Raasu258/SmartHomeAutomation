namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Source: "pdf-text" (aus eingebettetem PDF-Text, zuverlässig) oder "ocr" (per Tesseract aus einem Foto,
// Erkennungsfehler sind normal). Das UI zeigt bei "ocr" einen Hinweis, genauer zu prüfen.
public sealed record ReceiptExtractResultDto(IReadOnlyList<ReceiptLineSuggestionDto> Lines, string Source);
