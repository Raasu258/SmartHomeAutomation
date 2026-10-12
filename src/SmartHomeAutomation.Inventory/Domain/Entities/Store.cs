namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein Laden bzw. eine Kette ("Rewe", "Lidl"). Gültigkeitsbereich für laden-interne Barcodes.
internal sealed class Store
{
    public const int MaxNameLength = 50;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    private Store() { }  // für EF Core

    public Store(string name)
    {
        Id = Guid.CreateVersion7();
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
