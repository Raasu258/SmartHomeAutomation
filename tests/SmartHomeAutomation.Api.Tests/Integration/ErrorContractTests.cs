using System.Net;
using System.Text;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Welcher Fehler wird zu welchem Statuscode? Der Vertrag steht im DomainExceptionHandler.
public class ErrorContractTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task DuplicateName_Is409_EvenWithDifferentCase()
    {
        var product = await CreateFoodAsync("Mehl");

        var response = await PostAsync($"{Inventory}/products", new CreateProductRequest(product.Name.ToUpperInvariant(), MeasuringUnit.Gram, Food: null));

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task NonFoodAsIngredient_Is400()
    {
        var foil = await CreateAsync<ProductDto>($"{Inventory}/products", new CreateProductRequest(Unique("Alufolie"), MeasuringUnit.Piece, Food: null));

        var response = await PostAsync($"{Kitchen}/recipes",
            new CreateRecipeRequest("Folie", null, 2, "Test", [new IngredientInput(foil.Id, 1, MeasuringUnit.Piece, null)], []));

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeletingRecipeUsedInJob_Is409()
    {
        var recipe = await CreateRecipeAsync(2, (await CreateFoodAsync("Mehl"), 100));
        await CreateJobAsync((recipe, 2));

        await AssertStatusAsync(await Http.DeleteAsync($"{Kitchen}/recipes/{recipe.Id}"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletingLocationWithStock_Is409()
    {
        var entry = await AddStockAsync(await CreateFoodAsync("Mehl"), 100);

        await AssertStatusAsync(await Http.DeleteAsync($"{Inventory}/locations/{entry.StorageLocationId}"), HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("/api/inventory/products/")]
    [InlineData("/api/kitchen/recipes/")]
    [InlineData("/api/kitchen/jobs/")]
    public async Task UnknownId_Is404(string url) =>
        await AssertStatusAsync(await Http.GetAsync(url + Guid.NewGuid()), HttpStatusCode.NotFound);

    [Theory]
    [InlineData("{ kaputt")]
    [InlineData("""{ "name": "X", "defaultUnit": "Fass" }""")]   // Einheit gibt es nicht
    public async Task BrokenJson_Is400(string json)
    {
        var response = await Http.PostAsync($"{Inventory}/products", new StringContent(json, Encoding.UTF8, "application/json"));

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OriginFilter_OnlyReturnsMatchingProducts()
    {
        var product = await CreateFoodAsync("Selbst angelegt");

        Assert.Contains(await GetAsync<List<ProductDto>>($"{Inventory}/products?origin=UserCreated"), p => p.Id == product.Id);
        Assert.DoesNotContain(await GetAsync<List<ProductDto>>($"{Inventory}/products?origin=Seed"), p => p.Id == product.Id);
    }
}
