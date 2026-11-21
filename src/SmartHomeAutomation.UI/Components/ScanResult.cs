using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.UI.Components;

// Ergebnis von ScanDialog. Match gesetzt = lokal gefunden (einziger Treffer oder von Hand ausgewählt).
// Match null = Code unbekannt; Suggestion ist dann ein Best-Effort-Vorschlag von Open Food Facts oder null.
public sealed record ScanResult(string Code, Guid? StoreId, BarcodeMatchDto? Match, ExternalProductSuggestionDto? Suggestion);
