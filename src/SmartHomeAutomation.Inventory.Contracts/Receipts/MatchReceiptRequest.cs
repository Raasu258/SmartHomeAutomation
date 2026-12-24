namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Texte erneut zuordnen, wenn der Nutzer den Laden selbst wählt. Antwort: pro Text ein ReceiptMatchDto oder null,
// in derselben Reihenfolge.
public sealed record MatchReceiptRequest(Guid? StoreId, IReadOnlyList<string> Texts);
