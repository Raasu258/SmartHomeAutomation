using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

// Fallback für einen gescannten GTIN, der lokal keinem Produkt gehört. Null = kein Treffer,
// kein gültiger GTIN, oder die externe Quelle war nicht erreichbar — in jedem Fall kein Fehler.
public interface IExternalProductLookupService
{
    Task<ExternalProductSuggestionDto?> LookupAsync(string code, CancellationToken ct = default);
}
