using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein Code, an dem man eine Variante ("Mutti Passata 500 g") eines Produkts ("Passierte Tomaten") erkennt.
// Packungsgröße und Marke stehen an der Variante: Mehrere Codes (GTIN + Laden-Etikett) können dieselbe Packung meinen.
// Zwei Arten:
//   StoreId == null → GTIN, gilt weltweit (der Normalfall)
//   StoreId != null → laden-interner Code, gilt nur in diesem Laden
// Code und Laden sind die Identität des Barcodes und bleiben fest. Falsch angelegt → löschen und neu anlegen.
internal sealed class ProductBarcode
{
    public const int MaxCodeLength = 50;

    public Guid Id { get; private set; }
    public Guid VariantId { get; private set; }
    public string Code { get; private set; } = null!;
    public Guid? StoreId { get; private set; }

    private ProductBarcode() { }  // für EF Core

    public ProductBarcode(Guid variantId, string code, Guid? storeId)
    {
        if (variantId == Guid.Empty)
            throw new ArgumentException(T("Varianten-Id darf nicht leer sein."), nameof(variantId));
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        code = Gtin.Normalize(code);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code.Length, MaxCodeLength, nameof(code));

        var kind = KindOf(code);
        if (kind == BarcodeKind.StoreCode && storeId is null)
            throw new ArgumentException(T($"'{code}' ist kein weltweit gültiger GTIN, sondern ein laden-interner Code. Bitte den Laden angeben."), nameof(code));
        if (kind == BarcodeKind.Gtin && storeId is not null)
            throw new ArgumentException(T($"'{code}' ist ein GTIN und gilt in jedem Laden. Bitte ohne Laden anlegen."), nameof(code));

        Id = Guid.CreateVersion7();
        VariantId = variantId;
        Code = code;
        StoreId = storeId;
    }

    // Der Code verrät selbst, ob er weltweit gilt. Erwartet einen normalisierten Code (Gtin.Normalize).
    public static BarcodeKind KindOf(string code) =>
        Gtin.IsValid(code) && !Gtin.IsRestricted(code) ? BarcodeKind.Gtin : BarcodeKind.StoreCode;
}
