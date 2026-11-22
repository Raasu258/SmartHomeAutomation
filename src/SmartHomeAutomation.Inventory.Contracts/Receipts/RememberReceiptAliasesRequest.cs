namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Nach dem Buchen: "Dieser Bon-Text war in diesem Laden diese Variante." Beim nächsten Bon wird die Zeile
// dann automatisch zugeordnet. Gibt es den Text schon, gewinnt die neue Zuordnung.
public sealed record RememberReceiptAliasesRequest(Guid StoreId, IReadOnlyList<ReceiptAliasEntry> Entries);

public sealed record ReceiptAliasEntry(string Text, Guid VariantId);
