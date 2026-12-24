using System.Net;
using System.Net.Http.Json;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Einkaufsliste und Resteverwertung. Beide sehen den ganzen Haushalt, deshalb prüft jeder Test nur seine eigenen Produkte.
public class PlanningTests(ApiFixture api) : ApiTest(api)
{
    private const string List = $"{Kitchen}/shopping-list";
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task PlannedJobAndMinimum_AppearOnTheList_AndDisappearOnceStocked()
    {
        var flour = await CreateFoodAsync("Mehl");
        await SetMinimumAsync(flour, 200);
        await AddStockAsync(flour, 100);
        await CreateJobAsync((await CreateRecipeAsync(1, (flour, 100)), 3));

        Assert.Equal((400, MeasuringUnit.Gram), await MissingAsync(flour));   // 300 + 200 − 100

        await AddStockAsync(flour, 400);
        Assert.Null(await ItemAsync(flour));
    }

    // Beim Start reserviert der Job seine Ware. Sie darf dann nicht noch einmal auf der Liste stehen.
    [Fact]
    public async Task RunningJob_IsNotBoughtAgain()
    {
        var flour = await CreateFoodAsync("Mehl");
        await AddStockAsync(flour, 300);
        var job = await CreateJobAsync((await CreateRecipeAsync(1, (flour, 100)), 3));

        await AssertStatusAsync(await Http.PostAsync($"{Kitchen}/jobs/{job.Id}/start", null), HttpStatusCode.OK);

        Assert.Null(await ItemAsync(flour));
    }

    [Fact]
    public async Task JobFarInTheFuture_IsNotOnTheListYet()
    {
        var flour = await CreateFoodAsync("Mehl");
        var recipe = await CreateRecipeAsync(1, (flour, 100));
        await CreateAsync<JobDto>($"{Kitchen}/jobs",
            new CreateJobRequest("Geburtstag", null, DateTimeOffset.UtcNow.AddDays(30), [new JobItemInput(recipe.Id, 10)]));

        Assert.Null(await ItemAsync(flour));
    }

    [Fact]
    public async Task CheckedItem_StaysChecked_AndCannotBeDeleted()
    {
        var flour = await CreateFoodAsync("Mehl");
        await SetMinimumAsync(flour, 200);
        var item = (await ItemAsync(flour))!;

        await AssertStatusAsync(await Http.PutAsJsonAsync($"{List}/{item.Id}", new UpdateShoppingItemRequest(true), Json), HttpStatusCode.OK);

        Assert.True((await ItemAsync(flour))!.IsDone);
        await AssertStatusAsync(await Http.DeleteAsync($"{List}/{item.Id}"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task FreeText_StaysUntilDeleted()
    {
        var item = await CreateAsync<ShoppingItemDto>(List, new AddShoppingItemRequest("  4 Batterien AA "));

        Assert.Contains(item with { Text = "4 Batterien AA" }, await GetAsync<List<ShoppingItemDto>>(List));
        await AssertStatusAsync(await Http.DeleteAsync($"{List}/{item.Id}"), HttpStatusCode.NoContent);
        await AssertStatusAsync(await Http.DeleteAsync($"{List}/{item.Id}"), HttpStatusCode.NotFound);
        await AssertStatusAsync(await PostAsync(List, new AddShoppingItemRequest(" ")), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OpeningTheListOnManyDevices_AddsEveryProductOnce()
    {
        var flour = await CreateFoodAsync("Mehl");
        await SetMinimumAsync(flour, 200);

        var lists = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => GetAsync<List<ShoppingItemDto>>(List)));

        Assert.All(lists, list => Assert.Single(list, i => i.ProductId == flour.Id));
    }

    [Fact]
    public async Task UseUp_PrefersRecipesThatSaveMost_ThenNeedLeast()
    {
        var (milk, cream, rice) = (await CreateFoodAsync("Milch"), await CreateFoodAsync("Sahne"), await CreateFoodAsync("Reis"));
        await AddStockAsync(milk, 1000, Today.AddDays(2));
        await AddStockAsync(milk, 1000, Today.AddDays(90));
        await AddStockAsync(cream, 200, Today.AddDays(-1));   // schon abgelaufen: erst recht verwerten
        var both = await CreateRecipeAsync(1, (milk, 100), (cream, 100));
        var ready = await CreateRecipeAsync(1, (milk, 100));
        var needsRice = await CreateRecipeAsync(1, (milk, 100), (rice, 100));
        var unrelated = await CreateRecipeAsync(1, (rice, 100));

        var mine = new[] { both.Id, ready.Id, needsRice.Id, unrelated.Id };
        var suggestions = (await GetAsync<List<UseUpSuggestionDto>>($"{Kitchen}/recipes/use-up?days=3")).Where(s => mine.Contains(s.RecipeId)).ToList();

        Assert.Equal([(both.Id, 0), (ready.Id, 0), (needsRice.Id, 1)], suggestions.Select(s => (s.RecipeId, s.MissingIngredients)));
        Assert.Equal([(cream.Id, Today.AddDays(-1)), (milk.Id, Today.AddDays(2))], suggestions[0].UsesUp.Select(p => (p.ProductId, p.BestBefore)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(366)]
    public async Task UseUp_WithInvalidDays_Is400(int days) =>
        await AssertStatusAsync(await Http.GetAsync($"{Kitchen}/recipes/use-up?days={days}"), HttpStatusCode.BadRequest);

    private async Task SetMinimumAsync(ProductDto product, decimal minimum) =>
        await AssertStatusAsync(await Http.PutAsJsonAsync($"{Inventory}/products/{product.Id}", new UpdateProductRequest(
            product.Name, product.DefaultUnit, new FoodDetailsInput(FoodCategory.Other, DietType.Vegan, []), MinimumStock: minimum), Json), HttpStatusCode.OK);

    private async Task<ShoppingItemDto?> ItemAsync(ProductDto product) =>
        (await GetAsync<List<ShoppingItemDto>>(List)).SingleOrDefault(i => i.ProductId == product.Id);

    private async Task<(decimal?, MeasuringUnit?)> MissingAsync(ProductDto product) =>
        await ItemAsync(product) is { } item ? (item.Amount, item.Unit) : (null, null);
}
