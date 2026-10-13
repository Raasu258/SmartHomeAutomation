namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Eine frei anlegbare Kategorie für Produkte ("Putzmittel", "Batterien"). Zur Laufzeit erweiterbar, deshalb
// eine Entity und kein Enum wie FoodCategory. Kennt ihre Produkte nicht: Das Produkt verweist auf die Kategorie.
internal sealed class ProductCategory
{
    public const int MaxNameLength = 50;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    private ProductCategory() { }  // für EF Core

    public ProductCategory(string name)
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
