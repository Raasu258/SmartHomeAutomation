namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Für den Fall, dass der Nutzer den Laden im Dialog erst selbst wählt: Zeilentexte erneut zuordnen lassen.
// Antwort: pro Text ein ReceiptLineMatchDto oder null, in derselben Reihenfolge.
public sealed record MatchReceiptLinesRequest(Guid? StoreId, IReadOnlyList<string> Texts);
