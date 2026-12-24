using SmartHomeAutomation.Inventory.Contracts.Barcodes;

namespace SmartHomeAutomation.UI.Api;

public sealed class BarcodesApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/barcodes";

    // Foto rein, erkannte Codes zurück. Leer = kein Barcode gefunden.
    public Task<BarcodePhotoDto> ReadPhotoAsync(byte[] data, string contentType, CancellationToken ct = default) =>
        PostFileAsync<BarcodePhotoDto>($"{Base}/read-photo", data, contentType, "barcode", ct);

    // Bekannter Artikel oder Vorschlag. Ein unbekannter Code ist kein Fehler (Matches ist dann leer).
    public Task<BarcodeScanDto> ScanAsync(string code, CancellationToken ct = default) =>
        GetAsync<BarcodeScanDto>($"{Base}/scan/{Uri.EscapeDataString(code)}", ct);

    public Task<BarcodeMatchDto> AssignAsync(AssignBarcodeRequest request, CancellationToken ct = default) =>
        PostAsync<BarcodeMatchDto>(Base, request, ct);
}
