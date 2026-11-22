namespace SmartHomeAutomation.Inventory.Contracts.Variants;

// PUT ersetzt alles. Das Produkt wechselt man über /move, weil dabei die Packungsgröße umgerechnet werden muss.
public sealed record UpdateProductVariantRequest(string Name, decimal? PackageSize, string? Brand);
