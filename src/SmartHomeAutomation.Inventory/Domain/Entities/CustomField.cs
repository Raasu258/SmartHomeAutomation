using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein vom Nutzer angelegtes Zusatzfeld für Produkte ("Größe", "Farbe", "Geöffnet am").
// Beschreibt nur das Feld. Die Werte hängen als CustomFieldValue am jeweiligen Produkt.
internal sealed class CustomField
{
    public const int MaxNameLength = 50;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    // Nach dem Anlegen fest: Ein Wechsel (Text → Zahl) würde vorhandene Werte ungültig machen.
    public CustomFieldType Type { get; private set; }

    private CustomField() { }  // für EF Core

    public CustomField(string name, CustomFieldType type)
    {
        EnumGuard.ThrowIfUndefined(type);

        Id = Guid.CreateVersion7();
        Type = type;
        Rename(name);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }
}
