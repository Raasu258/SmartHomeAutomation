namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Welches Produkt hinter einem Kassenzettel-Text steckt: "TUERK. APFELTEE" bei Rewe → "Türkischer Apfeltee".
// Gilt nur für einen Laden, weil jede Kette ihre eigenen Abkürzungen druckt (wie laden-interne Barcodes).
// Wird beim Buchen aus dem Kassenzettel-Dialog gelernt, nicht von Hand gepflegt.
// Laden und Text sind die Identität, nur das Produkt darf sich ändern (Nutzer hat beim nächsten Bon umgestellt).
internal sealed class ProductReceiptAlias
{
    public const int MaxTextLength = 100;

    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public string Text { get; private set; } = null!;
    public Guid ProductId { get; private set; }

    private ProductReceiptAlias() { }  // für EF Core

    public ProductReceiptAlias(Guid storeId, string text, Guid productId)
    {
        if (storeId == Guid.Empty)
            throw new ArgumentException("Laden-Id darf nicht leer sein.", nameof(storeId));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        text = Normalize(text);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(text.Length, MaxTextLength, nameof(text));

        Id = Guid.CreateVersion7();
        StoreId = storeId;
        Text = text;
        ChangeProduct(productId);
    }

    public void ChangeProduct(Guid productId)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException("Produkt-Id darf nicht leer sein.", nameof(productId));
        ProductId = productId;
    }

    // Bons drucken mal "SPRITE  EW2L", mal "SPRITE EW2L" (per OCR erst recht). Gespeichert und gesucht wird
    // deshalb immer in derselben Form: Leerraum zusammengefasst, Großbuchstaben.
    public static string Normalize(string? text) =>
        text is null ? "" : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
