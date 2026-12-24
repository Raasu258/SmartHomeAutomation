using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Katalogeintrag: "Was ist das?" (nicht: wie viel liegt wo). Basisklasse der TPH-Hierarchie.
// Nicht-Lebensmittel (Spülmittel, Batterien) sind direkt ein Product, Lebensmittel ein FoodProduct.
// Barcodes hängen als ProductBarcode am Produkt: Ein Produkt kann viele konkrete Artikel haben.
internal class Product
{
    public const int MaxNameLength = 100;

    private readonly List<CustomFieldValue> _customFieldValues = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public MeasuringUnit DefaultUnit { get; private set; }

    // Wo das Produkt normalerweise liegt ("Mehl → Vorratsschrank"). Optional: Wer nur Rezepte nutzt, lässt es leer.
    // Der echte Bestand bekommt später einen eigenen Ort pro Charge, das hier ist der Vorschlag beim Einlagern.
    public Guid? DefaultStorageLocationId { get; private set; }
    public Guid? CategoryId { get; private set; }

    

    // Verweis auf ein StoredImage. Die Bytes liegen in einer eigenen Tabelle, damit Produktlisten sie nicht mitladen.
    public Guid? ImageId { get; private set; }
    
    public ProductOrigin Origin { get; private set; }

    // Archivieren statt Löschen: Andere Module (Kitchen) verweisen per Id auf Produkte,
    // ohne dass Inventory davon weiß. Ein hartes Löschen würde dort verwaiste Ids hinterlassen.
    public bool IsArchived { get; private set; }

    // Zum Löschen vorgemerkt: Das Produkt hat noch Bestand oder steckt in einem Rezept. Der ProductPurgeWorker
    // löscht es endgültig, sobald beides nicht mehr zutrifft. Bis dahin ist es archiviert.
    public DateTime? DeletionRequestedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    // Werte der vom Nutzer angelegten Zusatzfelder (CustomField). Pro Feld höchstens ein Wert.
    public IReadOnlyList<CustomFieldValue> CustomFieldValues => _customFieldValues;

    // So viel soll immer da sein (in der DefaultUnit). Weniger → Einkaufsliste. Null = kein Mindestbestand.
    public decimal? MinimumStock { get; private set; }

    // Leitungswasser: braucht man in fast jedem Rezept, lagert es aber nicht ein. Ohne diese Angabe ließe sich kein Job
    // starten, bevor jemand "Wasser" einlagert.
    public bool IsAlwaysAvailable { get; private set; }

    protected Product() { }  // für EF Core

    public Product(string name, MeasuringUnit defaultUnit, ProductOrigin origin)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        Rename(name);
        ChangeDefaultUnit(defaultUnit);
        EnumGuard.ThrowIfUndefined(origin);
        this.Origin = origin;
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeDefaultUnit(MeasuringUnit unit)
    {
        EnumGuard.ThrowIfUndefined(unit);
        DefaultUnit = unit;
    }

    // Ob der Lagerort existiert, prüft der Service: Die Entity kennt die anderen Lagerorte nicht.
    public void ChangeDefaultStorageLocation(Guid? locationId)
    {
        if (locationId == Guid.Empty)
            throw new ArgumentException(T("Lagerort-Id darf nicht leer sein. Kein Lagerort = null."), nameof(locationId));
        DefaultStorageLocationId = locationId;
    }
    
    public void ChangeCategory(Guid? categoryId)
    {
        if (categoryId == Guid.Empty)
            throw new ArgumentException(T("Kategorie-Id darf nicht leer sein. Keine Kategorie = null."), nameof(categoryId));
        CategoryId = categoryId;
    }

    public void ChangeStockRules(decimal? minimumStock, bool isAlwaysAvailable)
    {
        if (minimumStock is { } minimum)
            Quantity.ThrowIfInvalid(minimum, nameof(minimumStock));
        if (minimumStock is not null && isAlwaysAvailable)
            throw new ArgumentException(T("Was immer verfügbar ist, braucht keinen Mindestbestand."), nameof(minimumStock));

        MinimumStock = minimumStock;
        IsAlwaysAvailable = isAlwaysAvailable;
    }

    // Das Bild selbst legt der ProductImageService an. Die Entity merkt sich nur, welches es ist.
    public void ChangeImage(Guid? imageId)
    {
        if (imageId == Guid.Empty)
            throw new ArgumentException(T("Bild-Id darf nicht leer sein. Kein Bild = null."), nameof(imageId));
        ImageId = imageId;
    }

    public void Archive() => IsArchived = true;

    // Wiederherstellen nimmt auch die Löschvormerkung zurück: Wer das Produkt zurückholt, will es behalten.
    public void Restore()
    {
        IsArchived = false;
        DeletionRequestedAt = null;
    }

    // Ob sofort gelöscht werden darf (kein Bestand, in keinem Rezept), prüft der ProductCatalog.
    public void RequestDeletion()
    {
        Archive();
        DeletionRequestedAt ??= DateTime.UtcNow;   // Zweiter Löschversuch verschiebt den Zeitpunkt nicht.
    }
}
