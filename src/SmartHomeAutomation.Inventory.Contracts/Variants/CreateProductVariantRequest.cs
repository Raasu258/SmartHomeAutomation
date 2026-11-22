namespace SmartHomeAutomation.Inventory.Contracts.Variants;

// PackageSize in der DefaultUnit des Produkts.
public sealed record CreateProductVariantRequest(string Name, decimal? PackageSize = null, string? Brand = null);
