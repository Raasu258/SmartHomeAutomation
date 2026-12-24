using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Settings;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Das Zusammenspiel von Kitchen (Job) und Inventory (Bestand): starten reserviert, fertig verbraucht, abbrechen gibt zurück.
public class StockAndJobTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Start_ReservesScaledAmount_ButKeepsStock()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);

        var started = await ChangeAsync(job, "start");

        Assert.Equal(JobStatus.Running, started.Status);
        Assert.Equal(1000, await StockOfAsync(flour));
        Assert.Equal([new ProductAmount(flour.Id, 300, MeasuringUnit.Gram)], await ReservedAsync(job));

        // Die 300 g gehören dem Job, die übrigen 700 g darf man weiter nehmen.
        await AssertStatusAsync(await ConsumeAsync(flour, 701), HttpStatusCode.Conflict);
        await AssertStatusAsync(await ConsumeAsync(flour, 700), HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Complete_ConsumesReservation()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");

        var done = await ChangeAsync(job, "complete");

        Assert.Equal(JobStatus.Done, done.Status);
        Assert.Equal(700, await StockOfAsync(flour));
        Assert.Empty(await ReservedAsync(job));
    }

    [Fact]
    public async Task Fail_ConsumesOnlyLosses_AndFreesTheRest()
    {
        var (flour, job) = await FlourJobAsync(stock: 300, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");

        var failed = await ChangeAsync(job, "fail", new FailJobRequest([new ProductAmount(flour.Id, 0.05m, MeasuringUnit.Kilogram)]));

        Assert.Equal(JobStatus.Failed, failed.Status);
        Assert.Equal(250, await StockOfAsync(flour));
        await AssertStatusAsync(await ConsumeAsync(flour, 250), HttpStatusCode.NoContent);   // alles wieder frei
    }

    [Fact]
    public async Task Fail_WithMoreLostThanReserved_Is400_AndJobKeepsRunning()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");

        var response = await PostAsync(Url(job, "fail"), new FailJobRequest([new ProductAmount(flour.Id, 301, MeasuringUnit.Gram)]));

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(JobStatus.Running, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);
        Assert.Single(await ReservedAsync(job));
    }

    [Fact]
    public async Task Start_WithoutEnoughStock_Is409_NamesWhatIsMissing_AndReservesNothing()
    {
        var flour = await CreateFoodAsync("Mehl");
        var milk = await CreateFoodAsync("Milch", MeasuringUnit.Milliliter);
        await AddStockAsync(flour, 1000);
        var job = await CreateJobAsync((await CreateRecipeAsync(1, (flour, 100), (milk, 200)), 1));

        var response = await Http.PostAsync(Url(job, "start"), null);

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
        Assert.Contains($"200 Milliliter {milk.Name}", await response.Content.ReadAsStringAsync());
        Assert.Empty(await ReservedAsync(job));
        Assert.Equal(JobStatus.Pending, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);
    }

    [Fact]
    public async Task TwoJobs_CannotReserveTheSameStock()
    {
        var (flour, first) = await FlourJobAsync(stock: 500, perServing: 100, servings: 3);
        var second = await CreateJobAsync((await CreateRecipeAsync(1, (flour, 100)), 3));
        await ChangeAsync(first, "start");

        await AssertStatusAsync(await Http.PostAsync(Url(second, "start"), null), HttpStatusCode.Conflict);
        await ChangeAsync(first, "fail", new FailJobRequest([]));
        await ChangeAsync(second, "start");
    }

    [Fact]
    public async Task SameProductInTwoRecipes_IsReservedOnce_AsSum()
    {
        var flour = await CreateFoodAsync("Mehl");
        await AddStockAsync(flour, 1000);
        var job = await CreateJobAsync((await CreateRecipeAsync(2, (flour, 100)), 3), (await CreateRecipeAsync(1, (flour, 70)), 1));

        await ChangeAsync(job, "start");

        Assert.Equal(220, Assert.Single(await ReservedAsync(job)).Amount);   // 150 + 70
    }

    [Fact]
    public async Task RunningJob_CannotBeEditedOrDeleted()
    {
        var (_, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 1);
        await ChangeAsync(job, "start");

        var edit = await Http.PutAsJsonAsync($"{Kitchen}/jobs/{job.Id}", new UpdateJobRequest("Neu", null, DateTimeOffset.UtcNow, []), Json);

        await AssertStatusAsync(edit, HttpStatusCode.Conflict);
        await AssertStatusAsync(await Http.DeleteAsync($"{Kitchen}/jobs/{job.Id}"), HttpStatusCode.Conflict);
        await AssertStatusAsync(await Http.PostAsync(Url(job, "cancel"), null), HttpStatusCode.Conflict);
    }

    // Absturz zwischen "Inventory gespeichert" und "Kitchen gespeichert": Der Nutzer drückt den Knopf noch einmal.
    [Fact]
    public async Task SettlingTwice_ConsumesOnlyOnce()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");
        await using (var scope = Api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IStockReservationService>().ConsumeAsync(job.Id);

        await ChangeAsync(job, "complete");

        Assert.Equal(700, await StockOfAsync(flour));
    }

    [Fact]
    public async Task WithStorageDisabled_JobsRunWithoutStock()
    {
        var job = await CreateJobAsync((await CreateRecipeAsync(1, (await CreateFoodAsync("Mehl"), 100)), 1));
        await SetStorageEnabledAsync(false);
        try
        {
            await ChangeAsync(job, "start");
            Assert.Empty(await ReservedAsync(job));
            Assert.Equal(JobStatus.Done, (await ChangeAsync(job, "complete")).Status);
        }
        finally
        {
            await SetStorageEnabledAsync(true);   // gilt global, also auch für die anderen Tests
        }
    }

    [Fact]
    public async Task ReservedProduct_CannotChangeUnit()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");

        var response = await Http.PutAsJsonAsync($"{Inventory}/products/{flour.Id}",
            new UpdateProductRequest(flour.Name, MeasuringUnit.Kilogram, new FoodDetailsInput(FoodCategory.Other, DietType.Vegan, [])), Json);

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DiscardAndCorrect_ChangeOneBatch_ButNotReservedStock()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");
        var entry = Assert.Single(await GetAsync<List<StockEntryDto>>($"{Inventory}/stock?productId={flour.Id}"));
        var url = $"{Inventory}/stock/{entry.Id}";

        await AssertStatusAsync(await PostAsync($"{url}/discard", new DiscardStockRequest(701, MeasuringUnit.Gram)), HttpStatusCode.Conflict);
        await AssertStatusAsync(await PostAsync($"{url}/discard", new DiscardStockRequest(0.1m, MeasuringUnit.Kilogram)), HttpStatusCode.NoContent);
        Assert.Equal(900, await StockOfAsync(flour));

        await AssertStatusAsync(await CorrectAsync(url, 299), HttpStatusCode.Conflict);
        var corrected = await ReadAsync<StockEntryDto>(await CorrectAsync(url, 1200));
        Assert.Equal((1200, new DateOnly(2030, 1, 1)), (corrected.Amount, corrected.BestBefore));

        await AssertStatusAsync(await Http.DeleteAsync(url), HttpStatusCode.Conflict);
    }

    // Zwei Geräte nehmen gleichzeitig die letzte Packung. Ohne StockLock könnten beide Erfolg melden.
    [Fact]
    public async Task ConcurrentConsume_NeverTakesMoreThanAvailable()
    {
        var eggs = await CreateFoodAsync("Eier", MeasuringUnit.Piece);
        await AddStockAsync(eggs, 3);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ConsumeAsync(eggs, 1, MeasuringUnit.Piece)));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.NoContent));
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, await StockOfAsync(eggs));
    }

    [Fact]
    public async Task RecipeAvailability_CountsOnlyFreeStock()
    {
        var (flour, job) = await FlourJobAsync(stock: 1000, perServing: 100, servings: 3);
        await ChangeAsync(job, "start");
        var recipe = await CreateRecipeAsync(2, (flour, 400));

        var forTwo = Assert.Single(await GetAsync<List<IngredientAvailabilityDto>>($"{Kitchen}/recipes/{recipe.Id}/availability"));
        var forFour = Assert.Single(await GetAsync<List<IngredientAvailabilityDto>>($"{Kitchen}/recipes/{recipe.Id}/availability?servings=4"));

        Assert.Equal((400, 700, true), (forTwo.Required, forTwo.Available, forTwo.IsEnough));
        Assert.Equal((800, 700, false), (forFour.Required, forFour.Available, forFour.IsEnough));
    }

    // Leitungswasser lagert niemand ein. Trotzdem muss der Job starten.
    [Fact]
    public async Task AlwaysAvailableProduct_IsNeverMissing()
    {
        var water = await CreateAsync<ProductDto>($"{Inventory}/products", new CreateProductRequest(
            Unique("Wasser"), MeasuringUnit.Milliliter, new FoodDetailsInput(FoodCategory.Other, DietType.Vegan, []), IsAlwaysAvailable: true));
        var job = await CreateJobAsync((await CreateRecipeAsync(1, (water, 1000)), 1));

        Assert.Empty(await GetAsync<List<IngredientAvailabilityDto>>($"{Kitchen}/jobs/{job.Id}/availability"));
        await ChangeAsync(job, "start");
        Assert.Empty(await ReservedAsync(job));
    }

    // ---- Hilfen ----

    private async Task<(ProductDto Flour, JobDto Job)> FlourJobAsync(decimal stock, decimal perServing, int servings)
    {
        var flour = await CreateFoodAsync("Mehl");
        await AddStockAsync(flour, stock);
        return (flour, await CreateJobAsync((await CreateRecipeAsync(1, (flour, perServing)), servings)));
    }

    private async Task SetStorageEnabledAsync(bool enabled) =>
        await AssertStatusAsync(await Http.PutAsJsonAsync($"{Inventory}/settings", new UpdateInventorySettingsRequest(enabled), Json), HttpStatusCode.OK);

    private static string Url(JobDto job, string action) => $"{Kitchen}/jobs/{job.Id}/{action}";

    private async Task<JobDto> ChangeAsync(JobDto job, string action, object? body = null) =>
        await ReadAsync<JobDto>(body is null ? await Http.PostAsync(Url(job, action), null) : await PostAsync(Url(job, action), body));

    private Task<List<ProductAmount>> ReservedAsync(JobDto job) => GetAsync<List<ProductAmount>>(Url(job, "reserved"));

    private Task<HttpResponseMessage> ConsumeAsync(ProductDto product, decimal amount, MeasuringUnit unit = MeasuringUnit.Gram) =>
        PostAsync($"{Inventory}/products/{product.Id}/consume", new ConsumeStockRequest(amount, unit));

    private Task<HttpResponseMessage> CorrectAsync(string url, decimal amount) =>
        Http.PutAsJsonAsync(url, new CorrectStockEntryRequest(amount, MeasuringUnit.Gram, new DateOnly(2030, 1, 1)), Json);
}
