using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein konkreter Artikel ("Mutti Passata 500 g"), der zu einem allgemeinen Produkt ("Passierte Tomaten") gehört.
// Zwei Arten:
//   StoreId == null → GTIN, gilt weltweit (der Normalfall)
//   StoreId != null → laden-interner Code, gilt nur in diesem Laden
// Code und Laden sind die Identität des Barcodes und bleiben fest. Falsch angelegt → löschen und neu anlegen.
internal sealed class ProductBarcode
{
    public const int MaxCodeLength = 50;
    public const int MaxBrandLength = 100;

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Code { get; private set; } = null!;
    public Guid? StoreId { get; private set; }

    // In der DefaultUnit des Produkts (500 bei "Gram" = 500 g). Wird beim Einlagern als Menge vorgeschlagen.
    public decimal? PackageSize { get; private set; }
    public string? Brand { get; private set; }

    private ProductBarcode() { }  // für EF Core

    public ProductBarcode(Guid productId, string code, Guid? storeId, decimal? packageSize, string? brand)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        code = Gtin.Normalize(code);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code.Length, MaxCodeLength, nameof(code));

        var isGlobalGtin = Gtin.IsValid(code) && !Gtin.IsRestricted(code);
        if (storeId is null && !isGlobalGtin)
        {
            throw new ArgumentException(Gtin.IsValid(code)
                ? $"'{code}' ist ein laden-interner Code. Bitte mit Laden anlegen."
                : $"'{code}' ist kein gültiger GTIN (8, 12, 13 oder 14 Ziffern mit korrekter Prüfziffer).", nameof(code));
        }
        if (storeId is not null && isGlobalGtin)
            throw new ArgumentException($"'{code}' ist ein GTIN und gilt in jedem Laden. Bitte ohne Laden anlegen.", nameof(code));

        Id = Guid.CreateVersion7();
        ProductId = productId;
        Code = code;
        StoreId = storeId;
        ChangeDetails(packageSize, brand);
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

    // Die Packungsgröße hängt an der DefaultUnit des Produkts. Ändert die sich, muss sie mitwandern:
    // 500 g → 0,5 kg. Geht das nicht (g → Stück) oder bleibt nach dem Runden nichts übrig, wird sie gelöscht,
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
