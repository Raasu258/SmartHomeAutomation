namespace SmartHomeAutomation.Inventory.Domain.Entities;

// "Bei diesem Produkt hat Feld X den Wert Y." Gehört zum Aggregate Product.
// Der Wert ist immer Text in einem festen Format (Zahl "1.5", Ja/Nein "true"/"false", Datum "2026-10-14").
// Ob er zum Typ des Feldes passt, kann der Wert allein nicht prüfen: Er kennt nur die Id des Feldes.
internal sealed class CustomFieldValue
{
    public const int MaxValueLength = 200;

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid CustomFieldId { get; private set; }
    public string Value { get; private set; } = null!;

    private CustomFieldValue() { }  // für EF Core

    internal CustomFieldValue(Guid customFieldId, string value)
    {
        if (customFieldId == Guid.Empty)
            throw new ArgumentException(T("CustomFieldId darf nicht leer sein."), nameof(customFieldId));

        Id = Guid.CreateVersion7();
        CustomFieldId = customFieldId;
        ChangeValue(value);
    }

    internal void ChangeValue(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        value = value.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, MaxValueLength, nameof(value));
        Value = value;
    }
}
