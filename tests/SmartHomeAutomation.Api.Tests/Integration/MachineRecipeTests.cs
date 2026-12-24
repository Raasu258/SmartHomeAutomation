using System.Net;
using System.Net.Http.Json;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Api.Tests.Integration;

public class MachineRecipeTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task Draft_CanBeSaved_ReplacedAndDeleted()
    {
        var recipe = await CreatePastaAsync();
        Assert.Null(recipe.MachineRecipe);

        var draft = await GetAsync<List<MachineStepInput>>($"{Url(recipe)}/draft");
        var saved = await SaveAsync(recipe, draft);
        Assert.Equal([MachineStepKind.Manual, MachineStepKind.Heat], saved.MachineRecipe!.Steps.Select(s => s.Kind));   // Dosierbarkeit ist unbekannt

        var replaced = await SaveAsync(recipe, [new(MachineStepKind.Wait, Seconds: 5)]);
        Assert.Equal(5, Assert.Single(replaced.MachineRecipe!.Steps).Seconds);
        Assert.Contains("200 g", Assert.Single(replaced.MachineRecipe.Issues));

        await AssertStatusAsync(await Http.DeleteAsync(Url(recipe)), HttpStatusCode.NoContent);
        await AssertStatusAsync(await Http.DeleteAsync(Url(recipe)), HttpStatusCode.NotFound);
        Assert.Null((await GetAsync<RecipeDto>($"{Kitchen}/recipes/{recipe.Id}")).MachineRecipe);
    }

    // Name ändern ist harmlos. Andere Menge: Bis jemand das Maschinenrezept geprüft hat, wird nicht gekocht.
    [Fact]
    public async Task ChangedRecipe_BlocksCooking_UntilTheMachineRecipeIsChecked()
    {
        var recipe = await CreatePastaAsync();
        await SaveAsync(recipe, [new(MachineStepKind.Wait, Seconds: 5)]);
        var job = await CreateJobAsync((recipe, 2));

        var renamed = await UpdateAsync(recipe, recipe.Name + " neu", amount: 200);
        Assert.False(renamed.MachineRecipe!.IsOutdated);

        var changed = await UpdateAsync(recipe, recipe.Name, amount: 250);
        Assert.True(changed.MachineRecipe!.IsOutdated);
        Assert.Contains("wurde geändert", Assert.Single((await PlanAsync(job)).Problems));
        await AssertStatusAsync(await PostAsync($"{Kitchen}/run", new StartRunRequest(job.Id)), HttpStatusCode.Conflict);

        // Wer noch den alten Stand auf dem Bildschirm hat, kann ihn nicht als geprüft speichern.
        await AssertStatusAsync(await PutAsync(recipe, [new(MachineStepKind.Wait, Seconds: 5)]), HttpStatusCode.Conflict);
        await SaveAsync(changed, [new(MachineStepKind.Wait, Seconds: 5)]);
        Assert.Empty((await PlanAsync(job)).Problems);
    }

    [Fact]
    public async Task IncompleteStep_IsRejectedWithItsNumber()
    {
        var recipe = await CreatePastaAsync();

        var response = await PutAsync(recipe, [new(MachineStepKind.Wait, Seconds: 5), new(MachineStepKind.Heat)]);

        await AssertStatusAsync(response, HttpStatusCode.BadRequest);
        Assert.Contains("Maschinenschritt 2", await response.Content.ReadAsStringAsync());
    }

    private static string Url(RecipeDto recipe) => $"{Kitchen}/recipes/{recipe.Id}/machine";

    private async Task<RecipeDto> CreatePastaAsync()
    {
        var pasta = await CreateFoodAsync("Nudeln");
        return await CreateAsync<RecipeDto>($"{Kitchen}/recipes", new CreateRecipeRequest(Unique("Nudeln"), null, 2, "Test", [Pasta(pasta.Id, 200)], [Cook]));
    }

    private static IngredientInput Pasta(Guid id, decimal amount) => new(id, amount, MeasuringUnit.Gram, null);
    private static CookingStepInput Cook => new("Kochen", null, TimeSpan.FromMinutes(10), [new StepIngredientInput(0, 200)]);

    private async Task<RecipeDto> UpdateAsync(RecipeDto recipe, string name, decimal amount) =>
        await ReadAsync<RecipeDto>(await Http.PutAsJsonAsync($"{Kitchen}/recipes/{recipe.Id}",
            new UpdateRecipeRequest(name, null, 2, [Pasta(recipe.Ingredients[0].ProductId, amount)], [Cook]), Json));

    private Task<HttpResponseMessage> PutAsync(RecipeDto recipe, IReadOnlyList<MachineStepInput> steps) =>
        Http.PutAsJsonAsync(Url(recipe), new SaveMachineRecipeRequest(recipe.Revision, steps), Json);

    private async Task<RecipeDto> SaveAsync(RecipeDto recipe, IReadOnlyList<MachineStepInput> steps) =>
        await ReadAsync<RecipeDto>(await PutAsync(recipe, steps));

    private Task<JobPlanDto> PlanAsync(JobDto job) => GetAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan");
}
