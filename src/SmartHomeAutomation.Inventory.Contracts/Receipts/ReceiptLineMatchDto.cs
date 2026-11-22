namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Vorschlag für eine Bon-Zeile. VariantId null = nur das Produkt ist bekannt (Name passt), die Variante nicht.
public sealed record ReceiptLineMatchDto(Guid ProductId, Guid? VariantId);
