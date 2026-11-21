namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Eine erkannte Zeile vom Kassenzettel. Rein informativ: Nichts davon wird gespeichert, bevor der Nutzer
// die Zeile im UI bestätigt (dann über die normalen Produkt-/Bestand-Endpunkte).
public sealed record ReceiptLineSuggestionDto(string RawText, string Description, decimal? Price);
