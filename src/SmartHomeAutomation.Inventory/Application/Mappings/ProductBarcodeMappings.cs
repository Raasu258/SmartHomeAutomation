using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class ProductBarcodeMappings
{
    public static ProductBarcodeDto ToDto(this ProductBarcode barcode) => new(
        barcode.Id,
        barcode.ProductId,
        barcode.Code,
        barcode.StoreId is null ? BarcodeKind.Gtin : BarcodeKind.StoreCode,
        barcode.StoreId,
        barcode.PackageSize,
        barcode.Brand);
}
