namespace SmartHomeAutomation.Inventory.Contracts.Barcodes;

// Die Codes, die auf einem Foto erkannt wurden. Leer = keiner gefunden.
public sealed record BarcodePhotoDto(IReadOnlyList<string> Codes);
