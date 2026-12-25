using System.Net;
using System.Net.Http.Json;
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

        Assert.Empty((await RecipeAsync("Haferbrei mit Milch")).MachineRecipe!.Issues);
        Assert.Empty((await RecipeAsync("Reis mit Tomatensauce")).MachineRecipe!.Issues);
        Assert.Contains("Teller", Assert.Single((await RecipeAsync("Nudeln mit Tomatensauce")).MachineRecipe!.Issues));

        Task<RecipeDto> RecipeAsync(string name) => GetAsync<RecipeDto>($"{Kitchen}/recipes/{Assert.Single(names[name])}");
    }

    // Kocht die Küche etwas inzwischen anders, soll man das auch bei schon eingespielten Rezepten sehen. Eigene Änderungen bleiben.
    [Fact]
    public async Task OldSamples_AreBroughtUpToDate_UnlessSomeoneChangedThem()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        var ids = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).ToDictionary(r => r.Name, r => r.Id);
        var (rice, pasta) = (ids["Reis mit Tomatensauce"], ids["Nudeln mit Tomatensauce und Käse"]);

        // So sah das Rezept früher aus: ohne Abgießen.
        await using (var connection = new Npgsql.NpgsqlConnection(Api.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM kitchen.\"MachineSteps\" WHERE \"Kind\" = 'Drain'";
            Assert.True(await command.ExecuteNonQueryAsync() >= 4);
        }
        var own = await GetAsync<RecipeDto>($"{Kitchen}/recipes/{pasta}");
        await AssertStatusAsync(await Http.PutAsJsonAsync($"{Kitchen}/recipes/{pasta}/machine",
            new SaveMachineRecipeRequest(own.Revision, [new(MachineStepKind.Wait, Seconds: 5)]), Json), HttpStatusCode.OK);
        Assert.False(await HasDrainAsync(rice));

        await using (var restarted = Api.With())
            restarted.CreateClient().Dispose();   // beim Start holt die App es nach

        Assert.True(await HasDrainAsync(rice));
        Assert.Equal(MachineStepKind.Wait, Assert.Single((await GetAsync<RecipeDto>($"{Kitchen}/recipes/{pasta}")).MachineRecipe!.Steps).Kind);

        // Für die anderen Tests: wieder das Original
        await AssertStatusAsync(await Http.DeleteAsync($"{Kitchen}/recipes/{pasta}"), HttpStatusCode.NoContent);
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);

        async Task<bool> HasDrainAsync(Guid id) =>
            (await GetAsync<RecipeDto>($"{Kitchen}/recipes/{id}")).MachineRecipe!.Steps.Any(s => s.Kind == MachineStepKind.Drain);
    }
}
