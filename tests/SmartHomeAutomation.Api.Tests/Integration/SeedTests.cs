using System.Net;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Api.Tests.Integration;

public class SeedTests(ApiFixture api) : ApiTest(api)
{
    // Prüft products.json und recipes.json: Alles lässt sich anlegen, und die Rezepte sind für Maschinen beschrieben.
    [Fact]
    public async Task SeededRecipes_AreAutomatable_ExceptForPlating()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);   // zweimal schadet nicht

        var names = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).ToLookup(r => r.Name, r => r.Id);

        Assert.Empty((await RecipeAsync("Haferbrei mit Milch")).AutomationIssues);
        Assert.Empty((await RecipeAsync("Reis mit Tomatensauce")).AutomationIssues);
        Assert.Contains("Anrichten", Assert.Single((await RecipeAsync("Nudeln mit Tomatensauce")).AutomationIssues));

        Task<RecipeDto> RecipeAsync(string name) => GetAsync<RecipeDto>($"{Kitchen}/recipes/{Assert.Single(names[name])}");
    }
}
