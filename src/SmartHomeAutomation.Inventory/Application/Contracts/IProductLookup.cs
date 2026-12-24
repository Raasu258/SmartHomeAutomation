using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

// Fragt eine externe Datenbank nach einem GTIN, den die App nicht kennt. Wirft nicht, wenn die Quelle ausfällt,
// sondern meldet Unavailable: Scannen soll auch ohne Internet gehen.
public interface IProductLookup
{
    Task<(ExternalLookupStatus Status, ProductSuggestionDto? Suggestion)> FindAsync(string gtin, CancellationToken ct = default);
}
