using System.Net;
using System.Net.Http.Headers;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Barcodes;
using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Api.Tests.Integration;

public class ScanTests(ApiFixture api) : ApiTest(api)
{
    private const string Gtin = "4006381333931";
    private const string StoreCode = "2112345000008";

    // Der alte Fehler: Ein GTIN mit gewähltem Laden wurde abgelehnt, und der Code war weg.
    [Fact]
    public async Task Gtin_IgnoresStore_AndIsFoundAfterwards()
    {
        var product = await CreateFoodAsync("Nudeln");
        var store = await CreateStoreAsync();

        var assigned = await CreateAsync<BarcodeMatchDto>($"{Inventory}/barcodes",
            new AssignBarcodeRequest(Gtin, store.Id, product.Id, "Nudeln 500 g", null, 0.5m, MeasuringUnit.Kilogram));
        var scan = await GetAsync<BarcodeScanDto>($"{Inventory}/barcodes/scan/{Gtin}");

        Assert.Null(assigned.Barcode.StoreId);
        Assert.Equal(500, assigned.Variant.PackageSize);   // in der Einheit des Produkts
        Assert.Equal(product.Id, Assert.Single(scan.Matches).Product.Id);
        Assert.Equal(ExternalLookupStatus.NotNeeded, scan.Lookup);
    }

    [Fact]
    public async Task StoreCode_NeedsAStore()
    {
        var product = await CreateFoodAsync("Käse");
        var request = new AssignBarcodeRequest(StoreCode, null, product.Id, "Käsetheke", null, null, null);

        await AssertStatusAsync(await PostAsync($"{Inventory}/barcodes", request), HttpStatusCode.BadRequest);

        var store = await CreateStoreAsync();
        await CreateAsync<BarcodeMatchDto>($"{Inventory}/barcodes", request with { StoreId = store.Id });
        await AssertStatusAsync(await PostAsync($"{Inventory}/barcodes", request with { StoreId = store.Id }), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Receipt_BooksAllOrNothing()
    {
        var product = await CreateFoodAsync("Mehl");
        var location = await CreateLocationAsync();
        var good = new BookReceiptLine("MEHL", product.Id, null, 1000, MeasuringUnit.Gram, location.Id, 1, null);
        var bad = new BookReceiptLine("MILCH", product.Id, null, 1, MeasuringUnit.Liter, location.Id, 1, null);   // Liter bei Gramm

        var response = await PostAsync($"{Inventory}/receipts/book", new BookReceiptRequest(null, [good, bad]));

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, await StockOfAsync(product));
    }

    [Fact]
    public async Task Receipt_LearnsTextAndPackageSize()
    {
        var product = await CreateFoodAsync("Haferflocken");
        var store = await CreateStoreAsync();
        var location = await CreateLocationAsync();
        var text = Unique("KERNIGE FLOCKEN").ToUpperInvariant();

        await CreateAsync<object>($"{Inventory}/receipts/book", new BookReceiptRequest(store.Id,
            [new BookReceiptLine(text, product.Id, null, 1000, MeasuringUnit.Gram, location.Id, Pieces: 2, null)]));
        var matches = await CreateAsync<List<ReceiptMatchDto?>>($"{Inventory}/receipts/match", new MatchReceiptRequest(store.Id, [text, "GIBT ES NICHT"]));

        Assert.Equal([new ReceiptMatchDto(product.Id, 500), null], matches);
        Assert.Equal(1000, await StockOfAsync(product));
    }

    [Fact]
    public async Task ReceiptPhoto_IsReadThroughTheApi()
    {
        using var photo = new ByteArrayContent(await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Testdata", "receipt-tilted.jpg")));
        photo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { photo, "file", "bon.jpg" } };

        var receipt = await ReadAsync<ReceiptDto>(await Http.PostAsync($"{Inventory}/receipts/read", form));

        Assert.Equal("Rewe", receipt.StoreName);
        Assert.Contains(receipt.Lines, l => l is { Text: "TOFFIFEE 15ER", Quantity: 8 });
    }
}
