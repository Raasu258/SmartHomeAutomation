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
            throw new ArgumentException("Varianten-Id darf nicht leer sein.", nameof(variantId));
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
        VariantId = variantId;
        Code = code;
        StoreId = storeId;
    }
}
