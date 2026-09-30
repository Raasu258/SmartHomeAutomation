using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein Ort im Haushalt, an dem Vorräte liegen ("Kühlschrank", "Keller – Regal").
// Kennt seinen Bestand bewusst nicht: Der Bestand verweist auf den Ort, nicht umgekehrt.
internal sealed class StorageLocation
{
    public const int MaxNameLength = 50;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public StorageKind Kind { get; private set; }

    private StorageLocation() { }  // für EF Core

    public StorageLocation(string name, StorageKind kind)
    {
        Id = Guid.CreateVersion7();
        Rename(name);
        ChangeKind(kind);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeKind(StorageKind kind)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unbekannte Lagerart.");
        Kind = kind;
    }
}
