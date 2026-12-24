using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.UI.Components;

// Bearbeitungsstand einer Kassenzettel-Zeile. Product null = neues Produkt anlegen (NewName, IsFood).
public sealed class ReceiptRow
{
    private decimal? _packageSize;

    public ReceiptRow(ReceiptLineDto line, ProductDto? match, Guid? fallbackLocationId)
    {
        Line = line;
        // Zeilen ohne Preis hat der Server nicht verstanden, oft Werbung oder Adressreste.
        Include = line.Price is not null;
        NewName = ReceiptAmount.SuggestName(line.Text);
        LocationId = fallbackLocationId;
        SetProduct(match, match is null ? null : line.Match?.PackageSize, fallbackLocationId);
        AutoMatched = match is not null;
    }

    public ReceiptLineDto Line { get; }
    public bool Include { get; set; }

    public ProductDto? Product { get; private set; }

    // Vom Server zugeordnet. Nur solche Zeilen ändern sich, wenn der Nutzer den Laden wechselt.
    public bool AutoMatched { get; set; }
    public string NewName { get; set; }
    public bool IsFood { get; set; } = true;

    // null = nicht berechenbar, der Nutzer muss sie eintragen.
    public decimal? Amount { get; set; }
    public MeasuringUnit Unit { get; private set; }
    public Guid? LocationId { get; set; }
    public DateTime? BestBefore { get; set; }

    public bool IsComplete => Amount > 0 && LocationId is not null && (Product is not null || !string.IsNullOrWhiteSpace(NewName));

    public void SetProduct(ProductDto? product, decimal? packageSize, Guid? fallbackLocationId)
    {
        Product = product;
        AutoMatched = false;
        _packageSize = packageSize;
        Unit = product?.DefaultUnit ?? ReceiptAmount.SuggestUnit(Line.Text, Line.Unit);
        Amount = ReceiptAmount.Suggest(Line.Text, Line.Quantity, Line.Unit, Unit, _packageSize);
        LocationId = product?.DefaultStorageLocationId ?? fallbackLocationId;
    }

    public BookReceiptLine ToRequest() => new(
        Line.Text,
        Product?.Id,
        Product is null ? new NewReceiptProduct(NewName, Unit, IsFood) : null,
        Amount!.Value,
        Unit,
        LocationId!.Value,
        Line.Unit == MeasuringUnit.Piece ? Line.Quantity : null,
        BestBefore is { } date ? DateOnly.FromDateTime(date) : null);
}
