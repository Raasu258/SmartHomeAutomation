using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Eine konkrete Ausführung eines Produkts: "Toffifee" → "15er" (125 g) und "24er" (200 g).
// Bestand, Rezepte und Standard-Lagerort bleiben am Produkt. Die Variante sagt nur, wie viel in einer Packung steckt
// und woran man sie erkennt: Barcodes (ProductBarcode) und Kassenzettel-Texte (ProductReceiptAlias) zeigen auf sie.
// Gilt in jedem Laden. Was pro Laden verschieden ist (interne Codes, Bon-Abkürzungen), hängt an der Variante, nicht hier.
internal sealed class ProductVariant
{
    public const int MaxNameLength = 100;
    public const int MaxBrandLength = 100;

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Name { get; private set; } = null!;

    // In der DefaultUnit des Produkts (125 bei "Gram" = 125 g). Wird beim Einlagern pro Packung vorgeschlagen.
    public decimal? PackageSize { get; private set; }
    public string? Brand { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ProductVariant() { }  // für EF Core

    public ProductVariant(Guid productId, string name, decimal? packageSize, string? brand)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        MoveTo(productId);
        Rename(name);
        ChangeDetails(packageSize, brand);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeDetails(decimal? packageSize, string? brand)
    {
        if (packageSize is not null)
            Quantity.ThrowIfInvalid(packageSize.Value, nameof(packageSize));

        brand = string.IsNullOrWhiteSpace(brand) ? null : brand.Trim();
        if (brand is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(brand.Length, MaxBrandLength, nameof(brand));

        PackageSize = packageSize;
        Brand = brand;
    }

    // Umhängen an ein anderes Produkt, z. B. wenn der Kassenzettel-Import "TOFFIFEE 15ER" als eigenes Produkt angelegt hat.
    // Barcodes und Bon-Texte gehen mit, weil sie auf die Variante zeigen. Ob das Ziel existiert und ob die Packungsgröße
    // in dessen Einheit umgerechnet werden muss, regelt der Service.
    public void MoveTo(Guid productId)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException(T("Produkt-Id darf nicht leer sein."), nameof(productId));
        ProductId = productId;
    }

    // Die Packungsgröße hängt an der DefaultUnit des Produkts. Ändert die sich (oder zieht die Variante um), muss sie
    // mitwandern: 500 g → 0,5 kg. Geht das nicht (g → Stück) oder bleibt nach dem Runden nichts übrig, wird sie gelöscht,
    // statt mit falscher Einheit stehen zu bleiben.
    public void ConvertPackageSize(MeasuringUnit from, MeasuringUnit to)
    {
        if (PackageSize is not { } size || from == to)
            return;

        if (!MeasuringUnitConversion.TryConvert(size, from, to, out var converted))
        {
            PackageSize = null;
            return;
        }

        converted = decimal.Round(converted, Quantity.Scale);
        PackageSize = converted is > 0 and <= Quantity.Max ? converted : null;
    }
}
