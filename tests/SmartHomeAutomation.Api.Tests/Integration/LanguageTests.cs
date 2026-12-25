using System.Net;
using System.Net.Http.Json;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Receipts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;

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

    // Ein Produkt mit zwei Namen: Jeder Nutzer sieht überall seinen, auch in dem, was der Server zusammenbaut.
    [Fact]
    public async Task ProductName_FollowsTheRequest_Everywhere()
    {
        var (german, english) = (Unique("Eier"), Unique("Eggs"));
        var eggs = await CreateTranslatedAsync(german, english, minimumStock: 1000);
        await AddStockAsync(eggs, 5);
        var recipe = await CreateRecipeAsync(2, (eggs, 2));
        var job = await CreateJobAsync((recipe, 2));

        foreach (var (language, name) in new[] { ("de", german), ("en", english), ("fr", german), ("en", english) })
        {
            var plan = await GetAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", language);
            Assert.EndsWith(name, plan.Steps[0].Text);

            var shopping = await GetAsync<List<ShoppingItemDto>>($"{Kitchen}/shopping-list", language);
            Assert.Equal(name, shopping.Single(i => i.ProductId == eggs.Id).Text);

            var history = await GetAsync<List<StockMovementDto>>($"{Inventory}/stock/movements?productId={eggs.Id}", language);
            Assert.Equal(name, history.Single().ProductName);
        }
    }

    [Fact]
    public async Task ProductTranslations_AreReplacedOnUpdate_AndUnknownLanguagesRejected()
    {
        var product = await CreateTranslatedAsync(Unique("Milch"), "Milk");
        Assert.Equal("Milk", product.Translations!["en"]);

        Assert.Equal("Whole milk", (await UpdateAsync(new() { ["en"] = "Whole milk", ["de"] = "" })).Translations!.Single().Value);
        Assert.Empty((await UpdateAsync(null)).Translations!);

        var wrong = await Http.PutAsJsonAsync($"{Inventory}/products/{product.Id}", Request(new() { ["xx"] = "Milk" }), Json);
        await AssertStatusAsync(wrong, HttpStatusCode.BadRequest);

        UpdateProductRequest Request(Dictionary<string, string>? names) =>
            new(product.OriginalName, product.DefaultUnit, Food, Translations: names);
        async Task<ProductDto> UpdateAsync(Dictionary<string, string>? names)
        {
            await ReadAsync<ProductDto>(await Http.PutAsJsonAsync($"{Inventory}/products/{product.Id}", Request(names), Json));
            return await GetAsync<ProductDto>($"{Inventory}/products/{product.Id}");   // so, wie es in der Datenbank steht
        }
    }

    // Ein englischer Kassenzettel findet das deutsche Produkt, und es entsteht kein zweites.
    [Fact]
    public async Task Receipt_FindsTheProductByItsTranslatedName()
    {
        var english = Unique("Rolled oats");
        var oats = await CreateTranslatedAsync(Unique("Haferflocken"), english);
        var location = await CreateLocationAsync();

        var matches = await CreateAsync<List<ReceiptMatchDto?>>($"{Inventory}/receipts/match", new MatchReceiptRequest(null, [english.ToUpperInvariant()]));
        Assert.Equal(oats.Id, matches.Single()?.ProductId);

        await CreateAsync<object>($"{Inventory}/receipts/book", new BookReceiptRequest(null,
            [new BookReceiptLine(english, null, new NewReceiptProduct(english, MeasuringUnit.Piece, IsFood: false), 3, MeasuringUnit.Piece, location.Id, Pieces: null, null)]));
        Assert.Equal(3, await StockOfAsync(oats));
    }

    [Fact]
    public async Task SampleProducts_HaveEnglishNames()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);

        var samples = (await GetAsync<List<ProductDto>>($"{Inventory}/products")).Where(p => p.Origin == ProductOrigin.Seed).ToList();

        Assert.NotEmpty(samples);
        Assert.All(samples, p => Assert.True(p.Translations!.ContainsKey("en"), p.OriginalName));
    }

    [Fact]
    public async Task RecipeTexts_FollowTheRequest_Everywhere()
    {
        var (german, english) = (Unique("Rührei"), Unique("Scrambled eggs"));
        var recipe = await CreateAsync<RecipeDto>($"{Kitchen}/recipes", new CreateRecipeRequest(german, "Schnell.", 1, "Test", [],
            [new CookingStepInput("Eier verquirlen", "Mit der Gabel.", TimeSpan.Zero)]));
        var job = await CreateJobAsync((recipe, 1));
        await TranslateAsync(recipe.Id, new() { [german] = english, ["Eier verquirlen"] = "Whisk the eggs", ["Mit der Gabel."] = "With a fork." });

        foreach (var (language, name, step) in new[]
                 {
                     ("de", german, "Eier verquirlen. Mit der Gabel."), ("en", english, "Whisk the eggs. With a fork."), ("fr", german, "Eier verquirlen. Mit der Gabel.")
                 })
        {
            var shown = await GetAsync<RecipeDto>($"{Kitchen}/recipes/{recipe.Id}", language);
            Assert.Equal((name, "Schnell.", step), (shown.Name, shown.Description, $"{shown.Steps[0].Name}. {shown.Steps[0].Description}"));

            var summary = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes", language)).Single(r => r.Id == recipe.Id);
            Assert.Equal(name, summary.Name);
            Assert.True(summary.IsCalled(german) && summary.IsCalled(english));

            Assert.Equal(name, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}", language)).Items.Single().RecipeName);
            var planned = (await GetAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", language)).Steps.Single();
            Assert.Equal((name, step), (planned.RecipeName, planned.Text));
        }
    }

    // Wer auf Englisch bearbeitet, darf das deutsche Original nicht mit der Übersetzung überschreiben.
    [Fact]
    public async Task EditingInAnotherLanguage_ShowsTheOriginal_AndKeepsTranslations()
    {
        var recipe = await CreateAsync<RecipeDto>($"{Kitchen}/recipes", new CreateRecipeRequest("Brühe", null, 1, "Test", [],
            [new CookingStepInput("Ziehen lassen", null, TimeSpan.Zero), new CookingStepInput("Abgießen", null, TimeSpan.Zero)]));
        await TranslateAsync(recipe.Id, new() { ["Brühe"] = "Stock", ["Ziehen lassen"] = "Leave to infuse", ["Abgießen"] = "Drain" });

        var original = await GetAsync<RecipeDto>($"{Kitchen}/recipes/{recipe.Id}?original=true", "en");
        Assert.Equal(("Brühe", "Ziehen lassen"), (original.Name, original.Steps[0].Name));

        await AssertStatusAsync(await SendAsync(HttpMethod.Put, $"{Kitchen}/recipes/{recipe.Id}", "en", new UpdateRecipeRequest(original.Name, null, 1, [],
            [new CookingStepInput("Ziehen lassen", null, TimeSpan.Zero), new CookingStepInput("Vorsichtig abgießen", null, TimeSpan.Zero)])), HttpStatusCode.OK);

        var translations = await GetAsync<RecipeTranslationsDto>($"{Kitchen}/recipes/{recipe.Id}/translations");
        Assert.Equal(["Brühe", "Ziehen lassen", "Vorsichtig abgießen"], translations.Texts);
        Assert.Equal(["Brühe", "Ziehen lassen"], translations.Translations["en"].Keys.Order());
    }

    [Fact]
    public async Task RecipeTranslations_RejectUnknownTextsAndRecipes()
    {
        var recipe = await CreateRecipeAsync(1);

        await AssertStatusAsync(await PutTranslationsAsync(recipe.Id, new() { ["Gibt es nicht"] = "Nope" }), HttpStatusCode.BadRequest);
        await AssertStatusAsync(await PutTranslationsAsync(Guid.NewGuid(), []), HttpStatusCode.NotFound);
        await AssertStatusAsync(await Http.GetAsync($"{Kitchen}/recipes/{Guid.NewGuid()}/translations"), HttpStatusCode.NotFound);
    }

    // Prüft recipes-en.json: Wer recipes.json ändert, merkt hier, welcher Satz noch fehlt.
    [Fact]
    public async Task SampleRecipes_AreFullyTranslated_AndSeedingKeepsOwnTranslations()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        var recipes = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).Where(r => r.Name is "Grießbrei" or "Haferbrei mit Milch"
            or "Couscous mit Erbsen" or "Rote-Linsen-Suppe" or "Reis mit Tomatensauce" || r.Name.StartsWith("Nudeln mit")).ToList();
        Assert.Equal(8, recipes.Count);
        foreach (var recipe in recipes)
        {
            var translations = await GetAsync<RecipeTranslationsDto>($"{Kitchen}/recipes/{recipe.Id}/translations");
            Assert.Empty(translations.Texts.Except(translations.Translations["en"].Keys));
        }

        var pudding = recipes.Single(r => r.Name == "Grießbrei").Id;
        await TranslateAsync(pudding, new() { ["Grießbrei"] = "Grandma's semolina" });
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);

        var english = (await GetAsync<RecipeTranslationsDto>($"{Kitchen}/recipes/{pudding}/translations")).Translations["en"];
        Assert.Equal(("Grandma's semolina", "Stir in the semolina"), (english["Grießbrei"], english["Grieß einrühren"]));
    }

    private Task<HttpResponseMessage> PutTranslationsAsync(Guid recipeId, Dictionary<string, string> english) =>
        Http.PutAsJsonAsync($"{Kitchen}/recipes/{recipeId}/translations",
            new SaveRecipeTranslationsRequest(new Dictionary<string, Dictionary<string, string>> { ["en"] = english }), Json);

    private async Task TranslateAsync(Guid recipeId, Dictionary<string, string> english) =>
        await AssertStatusAsync(await PutTranslationsAsync(recipeId, english), HttpStatusCode.NoContent);

    private static FoodDetailsInput Food => new(FoodCategory.Other, DietType.Vegan, []);

    private Task<ProductDto> CreateTranslatedAsync(string german, string english, decimal? minimumStock = null) =>
        CreateAsync<ProductDto>($"{Inventory}/products", new CreateProductRequest(german, MeasuringUnit.Piece, Food,
            MinimumStock: minimumStock, Translations: new Dictionary<string, string> { ["en"] = english }));

    private async Task<T> GetAsync<T>(string url, string language) =>
        await ReadAsync<T>(await SendAsync(HttpMethod.Get, url, language));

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
