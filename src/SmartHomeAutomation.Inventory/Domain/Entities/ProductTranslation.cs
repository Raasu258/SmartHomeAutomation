namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Der Name eines Produkts in einer Sprache. Gibt es keinen, gilt Product.Name.
// Prüfen und Kürzen macht Product.Translate, deshalb nur von dort anlegen und ändern.
internal sealed class ProductTranslation
{
    public Guid ProductId { get; private set; }
    public string Language { get; private set; } = null!;   // Code aus Languages.All, z. B. "en"
    public string Name { get; private set; } = null!;

    private ProductTranslation() { }  // für EF Core

    internal ProductTranslation(Guid productId, string language, string name)
    {
        ProductId = productId;
        Language = language;
        Name = name;
    }

    internal void Rename(string name) => Name = name;
}
