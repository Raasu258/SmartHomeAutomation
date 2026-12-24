using System.Net;
using System.Net.Http.Json;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Receipts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Jede Art, Bestand zu ändern, muss im Verlauf stehen. Vergisst eine Stelle ihre Zeile, stimmt die Summe nicht mehr.
public class StockHistoryTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task EveryChange_IsRecorded_AndSumsUpToTheStock()
    {
        var flour = await CreateFoodAsync("Mehl");
        var entry = await AddStockAsync(flour, 1000);
        await BookReceiptAsync(flour, 500, entry.StorageLocationId);
        await AssertStatusAsync(await PostAsync($"{Inventory}/products/{flour.Id}/consume", new ConsumeStockRequest(0.2m, MeasuringUnit.Kilogram)), HttpStatusCode.NoContent);
        await AssertStatusAsync(await PostAsync($"{Inventory}/stock/{entry.Id}/discard", new DiscardStockRequest(50, MeasuringUnit.Gram)), HttpStatusCode.NoContent);
        await AssertStatusAsync(await CorrectAsync(entry, 700), HttpStatusCode.OK);

        var movements = await MovementsAsync(flour);

        // Neueste zuerst.
        Assert.Equal(
            [(StockMovementKind.Corrected, -50m), (StockMovementKind.Discarded, -50m), (StockMovementKind.Consumed, -200m),
             (StockMovementKind.Added, 500m), (StockMovementKind.Added, 1000m)],
            movements.Select(m => (m.Kind, m.Amount)));
        Assert.Equal(await StockOfAsync(flour), movements.Sum(m => m.Amount));
    }

    [Fact]
    public async Task Job_IsRecordedAsConsumed_AndLossAsDiscarded()
    {
        var flour = await CreateFoodAsync("Mehl");
        await AddStockAsync(flour, 1000);
        var recipe = await CreateRecipeAsync(1, (flour, 100));
        var done = await CreateJobAsync((recipe, 3));
        var failed = await CreateJobAsync((recipe, 2));

        await RunAsync(done, "start");
        await RunAsync(done, "complete");
        await RunAsync(failed, "start");
        await RunAsync(failed, "fail", new FailJobRequest([new ProductAmount(flour.Id, 40, MeasuringUnit.Gram)]));

        Assert.Equal(
            [(StockMovementKind.Discarded, -40m, failed.Id), (StockMovementKind.Consumed, -300m, done.Id)],
            (await MovementsAsync(flour)).Take(2).Select(m => (m.Kind, m.Amount, m.JobId!.Value)));
    }

    [Fact]
    public async Task ChangingOnlyTheDate_IsNoMovement()
    {
        var milk = await CreateFoodAsync("Milch");
        var entry = await AddStockAsync(milk, 1000);

        await AssertStatusAsync(await CorrectAsync(entry, 1000), HttpStatusCode.OK);

        Assert.Single(await MovementsAsync(milk));
    }

    // Die alte Zeile bleibt "1000 g", auch wenn das Produkt jetzt in kg geführt wird.
    [Fact]
    public async Task ChangingTheUnit_KeepsOldLinesReadable()
    {
        var flour = await CreateFoodAsync("Mehl");
        await AddStockAsync(flour, 1000);

        await ReadAsync<ProductDto>(await Http.PutAsJsonAsync($"{Inventory}/products/{flour.Id}",
            new UpdateProductRequest(flour.Name, MeasuringUnit.Kilogram, new FoodDetailsInput(FoodCategory.Other, DietType.Vegan, [])), Json));

        var movement = Assert.Single(await MovementsAsync(flour));
        Assert.Equal((1000, MeasuringUnit.Gram), (movement.Amount, movement.Unit));
    }

    [Fact]
    public async Task DeletedProduct_TakesItsHistoryAlong()
    {
        var flour = await CreateFoodAsync("Mehl");
        var entry = await AddStockAsync(flour, 1000);
        await AssertStatusAsync(await Http.DeleteAsync($"{Inventory}/stock/{entry.Id}"), HttpStatusCode.NoContent);

        await AssertStatusAsync(await Http.DeleteAsync($"{Inventory}/products/{flour.Id}"), HttpStatusCode.NoContent);

        Assert.Empty(await MovementsAsync(flour));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task InvalidTake_Is400(int take) =>
        await AssertStatusAsync(await Http.GetAsync($"{Inventory}/stock/movements?take={take}"), HttpStatusCode.BadRequest);

    private Task<List<StockMovementDto>> MovementsAsync(ProductDto product) =>
        GetAsync<List<StockMovementDto>>($"{Inventory}/stock/movements?productId={product.Id}");

    private async Task BookReceiptAsync(ProductDto product, decimal grams, Guid locationId) =>
        await AssertStatusAsync(await PostAsync($"{Inventory}/receipts/book", new BookReceiptRequest(null,
            [new BookReceiptLine(Unique("MEHL"), product.Id, null, grams, MeasuringUnit.Gram, locationId)])), HttpStatusCode.OK);

    private async Task RunAsync(JobDto job, string action, object? body = null) =>
        await AssertStatusAsync(await PostAsync($"{Kitchen}/jobs/{job.Id}/{action}", body ?? new { }), HttpStatusCode.OK);

    private Task<HttpResponseMessage> CorrectAsync(StockEntryDto entry, decimal amount) =>
        Http.PutAsJsonAsync($"{Inventory}/stock/{entry.Id}", new CorrectStockEntryRequest(amount, MeasuringUnit.Gram, new DateOnly(2030, 1, 1)), Json);
}
