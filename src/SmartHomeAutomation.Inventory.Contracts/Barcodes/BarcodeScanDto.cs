namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Alles, was die App nach einem Scan wissen muss, in einer Antwort.
//   Matches: bekannte Artikel. Mehrere sind möglich, wenn zwei Läden denselben internen Code verwenden.
//   Kind == StoreCode: Der Code gilt nur in einem Laden. Zum Zuordnen muss der Nutzer den Laden angeben.
//   Suggestion/Lookup: nur bei unbekannten GTINs, von Open Food Facts.
public sealed record BarcodeScanDto(
    string Code,
    BarcodeKind Kind,
    IReadOnlyList<BarcodeMatchDto> Matches,
    ProductSuggestionDto? Suggestion,
    ExternalLookupStatus Lookup);

public enum ExternalLookupStatus
{
    NotNeeded,    // Code ist bekannt oder laden-intern
    Found,
    NotFound,     // Open Food Facts kennt den Artikel nicht
    Unavailable   // nicht erreichbar oder zu langsam, später noch mal versuchen lohnt sich
}

// Vorschlag von Open Food Facts, der Nutzer kann alles ändern. Bewusst ohne Allergene: Dort lieber keine Angabe
// als eine falsche.
public sealed record ProductSuggestionDto(string Name, string? Brand, decimal? PackageAmount, MeasuringUnit? PackageUnit);
