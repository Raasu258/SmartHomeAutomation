namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Best-Effort-Vorschlag von Open Food Facts für einen unbekannten GTIN. Nichts davon ist verbindlich,
// der Nutzer sieht es nur als Vorausfüllung im Anlegen-Dialog und kann alles überschreiben.
// Absichtlich kein Food-Category/Allergen-Mapping: Open Food Facts' Taxonomie passt nicht zuverlässig auf unser
// Allergen-Enum, und bei Allergenen will man lieber gar keinen als einen falschen automatischen Vorschlag.
public sealed record ExternalProductSuggestionDto(
    string Code,
    string Name,
    string? Brand,
    string? ImageUrl);
