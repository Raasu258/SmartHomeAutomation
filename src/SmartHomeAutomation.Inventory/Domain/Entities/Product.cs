using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Katalogeintrag: "Was ist das?" (nicht: wie viel liegt wo). Basisklasse der TPH-Hierarchie.
// Nicht-Lebensmittel (Spülmittel, Batterien) sind direkt ein Product, Lebensmittel ein FoodProduct.
internal class Product
{
    public const int MaxNameLength = 100;
    public const int MaxBarcodeLength = 50;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public MeasuringUnit DefaultUnit { get; private set; }
    public string? Barcode { get; private set; }

    // Archivieren statt Löschen: Andere Module (Kitchen) verweisen per Id auf Produkte,
    // ohne dass Inventory davon weiß. Ein hartes Löschen würde dort verwaiste Ids hinterlassen.
    public bool IsArchived { get; private set; }
    public DateTime CreatedAt { get; private set; }

    protected Product() { }  // für EF Core

    public Product(string name, MeasuringUnit defaultUnit, string? barcode = null)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        Rename(name);
        ChangeDefaultUnit(defaultUnit);
        ChangeBarcode(barcode);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeDefaultUnit(MeasuringUnit unit) => DefaultUnit = unit;

    public void ChangeBarcode(string? barcode)
    {
        barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        if (barcode is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(barcode.Length, MaxBarcodeLength, nameof(barcode));
        Barcode = barcode;
    }

    public void Archive() => IsArchived = true;

    public void Restore() => IsArchived = false;
}
