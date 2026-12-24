using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Inventory.Contracts.StorageLocations;
using SmartHomeAutomation.Inventory.Contracts.Stores;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Basis für Integrationstests. Alle teilen sich eine Datenbank, deshalb legt jeder Test eigene Daten mit
// eindeutigen Namen an und prüft nur die.
[Collection(ApiCollection.Name)]
public abstract class ApiTest(ApiFixture api)
{
    protected const string Inventory = "/api/inventory";
    protected const string Kitchen = "/api/kitchen";

    // Wie in der App: camelCase und Enums als Text.
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected ApiFixture Api => api;
    protected HttpClient Http => api.Http;

    protected static string Unique(string name) => $"{name} {Guid.NewGuid():N}";

    protected Task<HttpResponseMessage> PostAsync(string url, object body) => Http.PostAsJsonAsync(url, body, Json);

    protected async Task<T> GetAsync<T>(string url) => (await Http.GetFromJsonAsync<T>(url, Json))!;

    protected async Task<T> CreateAsync<T>(string url, object body) => await ReadAsync<T>(await PostAsync(url, body));

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        await AssertStatusAsync(response, HttpStatusCode.OK, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    // Zeigt im Fehlerfall auch die Meldung der Api, nicht nur "409 statt 200".
    protected static async Task AssertStatusAsync(HttpResponseMessage response, params HttpStatusCode[] expected) =>
        Assert.True(expected.Contains(response.StatusCode),
            $"Erwartet {string.Join("/", expected)}, war {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    // ---- Testdaten ----

    protected Task<ProductDto> CreateFoodAsync(string name, MeasuringUnit unit = MeasuringUnit.Gram) =>
        CreateAsync<ProductDto>($"{Inventory}/products",
            new CreateProductRequest(Unique(name), unit, new FoodDetailsInput(FoodCategory.Other, DietType.Vegan, [])));

    protected Task<StorageLocationDto> CreateLocationAsync() =>
        CreateAsync<StorageLocationDto>($"{Inventory}/locations", new CreateStorageLocationRequest(Unique("Regal"), StorageKind.Ambient));

    protected Task<StoreDto> CreateStoreAsync() =>
        CreateAsync<StoreDto>($"{Inventory}/stores", new CreateStoreRequest(Unique("Laden")));

    protected async Task<StockEntryDto> AddStockAsync(ProductDto product, decimal amount, DateOnly? bestBefore = null) =>
        await CreateAsync<StockEntryDto>($"{Inventory}/stock",
            new AddToStockRequest(product.Id, (await CreateLocationAsync()).Id, amount, product.DefaultUnit, bestBefore));

    protected async Task<decimal> StockOfAsync(ProductDto product) =>
        (await GetAsync<List<StockEntryDto>>($"{Inventory}/stock?productId={product.Id}")).Sum(e => e.Amount);

    protected Task<RecipeDto> CreateRecipeAsync(int servings, params (ProductDto Product, decimal Amount)[] ingredients) =>
        CreateAsync<RecipeDto>($"{Kitchen}/recipes", new CreateRecipeRequest(Unique("Rezept"), null, servings, "Test",
            ingredients.Select(i => new IngredientInput(i.Product.Id, i.Amount, i.Product.DefaultUnit, null)).ToList(), []));

    protected Task<JobDto> CreateJobAsync(params (RecipeDto Recipe, int Servings)[] items) =>
        CreateAsync<JobDto>($"{Kitchen}/jobs", new CreateJobRequest("Abendessen", null, DateTimeOffset.UtcNow.AddHours(2),
            items.Select(i => new JobItemInput(i.Recipe.Id, i.Servings)).ToList()));
}
