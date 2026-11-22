namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Eine erkannte Zeile vom Kassenzettel. Rein informativ: Nichts davon wird gespeichert, bevor der Nutzer
// die Zeile im UI bestätigt (dann über die normalen Produkt-/Bestand-Endpunkte).
// Quantity/Unit kommen aus der Mengenzeile darunter ("8 Stk x 1,11" → 8 Stück, "0,820 kg x 1,49 EUR/kg" → 0,82 kg),
// ohne Mengenzeile 1 Stück. MatchedProductId: gelernte Zuordnung für diesen Laden oder exakt gleicher Produktname.
public sealed record ReceiptLineSuggestionDto(
    string RawText,
    string Description,
    decimal? Price,
    decimal Quantity,
    MeasuringUnit Unit,
    decimal? UnitPrice,
    Guid? MatchedProductId);
