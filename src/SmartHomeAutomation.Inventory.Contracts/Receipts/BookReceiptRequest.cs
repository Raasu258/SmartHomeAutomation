namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// Bucht einen ganzen Kassenzettel. Alles oder nichts: Ist eine Zeile ungültig, wird keine gebucht.
// Mit StoreId merkt sich die App, welcher Bon-Text in diesem Laden welches Produkt ist.
public sealed record BookReceiptRequest(Guid? StoreId, IReadOnlyList<BookReceiptLine> Lines);

// Genau eins von ProductId (bestehendes Produkt) und NewProduct (neu anlegen) ist gesetzt.
// Pieces: Anzahl Packungen laut Bon, null bei gewogener Ware. Damit lernt die App die Packungsgröße:
// 8 Packungen = 1000 g → beim nächsten Mal schlägt sie 125 g pro Packung vor.
public sealed record BookReceiptLine(
    string Text,
    Guid? ProductId,
    NewReceiptProduct? NewProduct,
    decimal Amount,
    MeasuringUnit Unit,
    Guid StorageLocationId,
    decimal? Pieces = null,
    DateOnly? BestBefore = null);

// Unit wird die DefaultUnit des neuen Produkts. Gibt es schon ein Produkt mit diesem Namen, wird es verwendet.
public sealed record NewReceiptProduct(string Name, MeasuringUnit Unit, bool IsFood);
