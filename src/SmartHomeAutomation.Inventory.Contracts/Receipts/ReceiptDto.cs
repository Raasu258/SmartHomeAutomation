namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Ergebnis von POST /receipts/read. Nichts davon ist gespeichert, gebucht wird erst mit POST /receipts/book.
// StoreId: der erkannte Laden. Ist sie null und StoreName gesetzt, steht eine bekannte Kette auf dem Bon,
// die noch nicht als Laden angelegt ist. Beides null: Laden nicht erkannt.
public sealed record ReceiptDto(Guid? StoreId, string? StoreName, IReadOnlyList<ReceiptLineDto> Lines);

// Eine Artikelzeile. Quantity/Unit so, wie sie auf dem Bon stehen: 8 Stück oder 0,82 kg.
// Price null = Zeile nicht sicher gelesen.
public sealed record ReceiptLineDto(string Text, decimal? Price, decimal Quantity, MeasuringUnit Unit, ReceiptMatchDto? Match);

// Das Produkt, zu dem die Zeile gehört. PackageSize: Inhalt einer Packung in der DefaultUnit des Produkts, wenn bekannt.
public sealed record ReceiptMatchDto(Guid ProductId, decimal? PackageSize);
