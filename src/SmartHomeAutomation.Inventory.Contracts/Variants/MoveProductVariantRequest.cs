namespace SmartHomeAutomation.Inventory.Contracts.Variants;

// Variante an ein anderes Produkt hängen. Barcodes und gelernte Bon-Texte gehen mit,
// die Packungsgröße wird in die Einheit des Ziels umgerechnet (oder entfällt, wenn das nicht geht).
public sealed record MoveProductVariantRequest(Guid ProductId);
