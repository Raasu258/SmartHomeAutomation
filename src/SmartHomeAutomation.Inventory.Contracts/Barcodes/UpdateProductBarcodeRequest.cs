namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Code und Laden sind fest. Falsch angelegt → löschen und neu anlegen.
public sealed record UpdateProductBarcodeRequest(decimal? PackageSize, string? Brand);
