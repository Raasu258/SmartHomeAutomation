using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Eine Zeile der Einkaufsliste. Zwei Arten:
//   freier Text  "4 Batterien AA", vom Nutzer. Bleibt, bis er sie löscht.
//   berechnet    "Milch, 500 ml", weil sie fehlt (ProductId gesetzt). Legt der ShoppingListService an und löscht sie
//                wieder, sobald genug da ist.
internal sealed class ShoppingItem
{
    public const int MaxTextLength = 200;

    public Guid Id { get; private set; }
    public string Text { get; private set; } = null!;
    public Guid? ProductId { get; private set; }   // ohne FK, das Produkt liegt im Inventory-Modul
    public decimal? Amount { get; private set; }
    public MeasuringUnit? Unit { get; private set; }
    public bool IsDone { get; private set; }       // liegt im Einkaufswagen
    public DateTime CreatedAt { get; private set; }

    public bool IsCalculated => ProductId is not null;

    private ShoppingItem() { }  // für EF Core

    public ShoppingItem(string text)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        ChangeText(text);
    }

    public ShoppingItem(Guid productId, string productName, decimal amount, MeasuringUnit unit) : this(productName)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException(T("ProductId darf nicht leer sein."), nameof(productId));
        ProductId = productId;
        ChangeShortage(productName, amount, unit);
    }

    // Es fehlt inzwischen mehr oder weniger als beim letzten Mal.
    public void ChangeShortage(string productName, decimal amount, MeasuringUnit unit)
    {
        if (!IsCalculated)
            throw new InvalidOperationException("Freier Text hat keine berechnete Menge.");
        Quantity.ThrowIfInvalid(amount);
        EnumGuard.ThrowIfUndefined(unit);

        // Abgehakt war die alte Menge. Fehlt jetzt mehr (neuer Job geplant), muss man doch noch einmal los.
        if (amount > Amount || unit != Unit)
            IsDone = false;

        ChangeText(productName);
        Amount = amount;
        Unit = unit;
    }

    public void SetDone(bool isDone) => IsDone = isDone;

    private void ChangeText(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        text = text.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(text.Length, MaxTextLength, nameof(text));
        Text = text;
    }
}
