using System.Net;
using System.Net.Http.Json;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Der Server antwortet in der Sprache, die im Header Accept-Language steht. App und 3D-Ansicht schicken ihn mit.
public class LanguageTests(ApiFixture api) : ApiTest(api)
{
    [Theory]
    [InlineData(null, "Ein Produkt mit dem Namen")]                 // ohne Angabe: Einstellung Language, sonst Deutsch
    [InlineData("de", "Ein Produkt mit dem Namen")]
    [InlineData("en", "A product named")]
    [InlineData("en-US,en;q=0.9,de;q=0.8", "A product named")]      // so schickt es ein Browser
    [InlineData("fr", "Ein Produkt mit dem Namen")]
    public async Task ErrorMessages_FollowTheRequest(string? language, string expected)
    {
        var product = await CreateFoodAsync("Mehl");

        var response = await SendAsync(HttpMethod.Post, $"{Inventory}/products", language,
            new CreateProductRequest(product.Name, MeasuringUnit.Gram, Food: null));

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task JobPlan_FollowsTheRequest_IncludingUnitsAndDecimals()
    {
        var eggs = await CreateFoodAsync("Eier", MeasuringUnit.Piece);
        var job = await CreateJobAsync((await CreateRecipeAsync(2, (eggs, 1.5m)), 2));

        Assert.Equal($"Bereitlegen, kein Schritt gibt es zu: 1,5 Stück {eggs.Name}", await FirstStepAsync("de"));
        Assert.Equal($"Have ready, no step adds it: 1.5 pcs {eggs.Name}", await FirstStepAsync("en"));

        async Task<string> FirstStepAsync(string language) =>
            (await ReadAsync<JobPlanDto>(await SendAsync(HttpMethod.Get, $"{Kitchen}/jobs/{job.Id}/plan", language))).Steps[0].Text;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? language, object? body = null)
    {
        var request = new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: Json)
        };
        if (language is not null)
            request.Headers.Add("Accept-Language", language);
        return Http.SendAsync(request);
    }
}
