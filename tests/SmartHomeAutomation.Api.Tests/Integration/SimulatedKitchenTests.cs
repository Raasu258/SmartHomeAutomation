extern alias Simulator;

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Simulator::SmartHomeAutomation.Simulator;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Alles zusammen: Api, MQTT-Broker und der echte Simulator, im Zeitraffer. Nur das 3D-Modell fehlt.
public class SimulatedKitchenTests(ApiFixture api) : ApiTest(api), IAsyncLifetime
{
    private const string Live = $"{Kitchen}/live";
    private const string Stations = $"{Kitchen}/stations";
    private const string Run = $"{Kitchen}/run";

    private TestBroker _broker = null!;
    private WebApplicationFactory<Program> _app = null!;
    private SimulatorWorker _simulator = null!;
    private HttpClient _http = null!;

    public async Task InitializeAsync()
    {
        _broker = await TestBroker.StartAsync();
        _app = Api.With(("Mqtt:Host", "127.0.0.1"), ("Mqtt:Port", _broker.Port.ToString()));
        _http = _app.CreateClient();
        _simulator = new SimulatorWorker(new SimulatorSettings { Host = "127.0.0.1", Port = _broker.Port }, NullLogger<SimulatorWorker>.Instance);
        await _simulator.StartAsync(CancellationToken.None);
        await SendAsync(HttpMethod.Put, $"{Live}/speed", new ChangeSpeedRequest(300));
    }

    public async Task DisposeAsync()
    {
        await _http.PostAsync($"{Run}/stop", null);
        foreach (var station in (await GetLiveAsync()).Stations)
            await _http.DeleteAsync($"{Stations}/{station.Station.Id}");
        await _simulator.StopAsync(CancellationToken.None);
        _simulator.Dispose();
        await _app.DisposeAsync();
        await _broker.DisposeAsync();
    }

    [Fact]
    public async Task DefaultKitchen_CooksASeededRecipeAlone_AndBooksTheIngredients()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        var products = await GetAsync<List<ProductDto>>($"{Inventory}/products");
        var oats = products.First(p => p is { Name: "Haferflocken", Origin: ProductOrigin.Seed });
        await AddStockAsync(oats, 500);
        await AddStockAsync(products.First(p => p is { Name: "Milch", Origin: ProductOrigin.Seed }), 1000);
        var before = await StockOfAsync(oats);

        var porridge = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).First(r => r.Name == "Haferbrei mit Milch");
        var job = await CreateAsync<JobDto>($"{Kitchen}/jobs",
            new CreateJobRequest("Frühstück", null, DateTimeOffset.UtcNow, [new JobItemInput(porridge.Id, 2)]));

        await StartAsync(job.Id);
        // Von außen beenden geht nicht, solange der Herd an sein könnte.
        await AssertStatusAsync(await _http.PostAsync($"{Kitchen}/jobs/{job.Id}/complete", null), HttpStatusCode.Conflict);
        var run = await WaitForRunAsync(r => r.Status != RunStatus.Cooking);

        Assert.True(run.Status == RunStatus.Finished, $"{run.Status}: {run.Message}");
        Assert.All(run.Steps, s => Assert.Equal(RunStepState.Done, s.State));
        Assert.Contains(run.Steps, s => s is { RecipeStep: "Milch erhitzen", Text: "Auf 90 °C erhitzen, 50 % Leistung. Milch brennt leicht an, deshalb halbe Leistung" });
        await WaitUntilAsync(async () => (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status == JobStatus.Done);
        Assert.Equal(before - 160, await StockOfAsync(oats));

        // Im Vorratsschrank waren 1000 g, und der Topf steht in der Ausgabe. Stationen melden sich nur alle halbe Sekunde,
        // deshalb kann der Stand kurz nach dem Ende noch der alte sein.
        await WaitUntilAsync(async () =>
        {
            var stations = (await GetLiveAsync()).Stations;
            var servings = stations.Where(s => s.Station.Kind == StationKind.Serving).Select(s => s.Station.Id);
            return ContentOf(stations, "Vorratsschrank", "Haferflocken") == 840 && ContentOf(stations, "Kühlschrank", "Milch") == 1400
                   && stations.Single(s => s.Station.Kind == StationKind.Transporter).State!.Pots is [{ At: { } at }] && servings.Contains(at);
        });
    }

    // Alle Rezepte aus recipes.json. Von Hand ist nur, was Handarbeit sein soll.
    [Fact]
    public async Task DefaultKitchen_CanCookEverySeededRecipe()
    {
        var job = await PrepareDefaultKitchenAsync(_ => true);

        var plan = (await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!;

        Assert.Empty(plan.Problems);
        Assert.All(plan.Steps.Where(s => s.IsByHand), s => Assert.True(s.Text.Contains("leer wieder hinstellen") || s.Text.Contains("Teller"), s.Text));
    }

    // Wasser aus der Leitung, Gefrorenes aus dem Gefrierschrank, Trockenes aus dem Schrank.
    [Fact]
    public async Task DefaultKitchen_CooksFrozenPeas_WithoutAnyRealStock()
    {
        var job = await PrepareDefaultKitchenAsync(r => r.Name == "Couscous mit Erbsen");
        await StartAsync(job.Id, isTest: true);

        var run = await WaitForRunAsync(r => r.Status != RunStatus.Cooking);

        Assert.True(run.Status == RunStatus.Finished, $"{run.Status}: {run.Message}");
        Assert.Contains(run.Steps, s => s.Text == "150 g Erbsen, tiefgekühlt in den Topf schütten");
        var stations = (await GetLiveAsync()).Stations;
        Assert.Equal(1350, ContentOf(stations, "Kühlschrank", "Erbsen, tiefgekühlt"));
        Assert.All(stations.SelectMany(s => s.Station.Contents), i => Assert.False(i.IsOut));   // der Behälter ist wieder an seinem Platz
        Assert.Equal((497, 740), (ContentOf(stations, "Gewürzkarussell", "Salz"), ContentOf(stations, "Auslauf", "Olivenöl")));
    }

    // Nudeln kochen, während die Suppe köchelt. Zwei Töpfe, ein Band, ein Rührer, und niemand muss helfen.
    [Fact]
    public async Task DefaultKitchen_CooksTwoRecipesAtTheSameTime()
    {
        await SendAsync(HttpMethod.Put, $"{Live}/speed", new ChangeSpeedRequest(100));   // sonst heizen beide nur eine halbe Sekunde zusammen
        var job = await PrepareDefaultKitchenAsync(r => r.Name is "Grießbrei" or "Couscous mit Erbsen");
        await StartAsync(job.Id, isTest: true);

        var hobsAtOnce = 0;
        var run = await WaitForLiveAsync(live =>
        {
            hobsAtOnce = Math.Max(hobsAtOnce, live.Stations.Count(s => s.Station.Kind == StationKind.Hob && s.State?.CommandId is not null));
            return live.Run!.Status != RunStatus.Cooking;
        });

        Assert.True(run.Status == RunStatus.Finished, $"{run.Status}: {run.Message}");
        Assert.All(run.Steps, s => Assert.Equal(RunStepState.Done, s.State));
        Assert.DoesNotContain(run.Steps, s => s.IsByHand);
        Assert.Equal(2, hobsAtOnce);
        var live = await GetLiveAsync();
        var pots = live.Vessels.Where(v => v is { Kind: VesselKind.Pot, Slot: null }).ToList();
        Assert.Equal(live.Stations.Where(s => s.Station.Kind == StationKind.Serving).Select(s => s.Station.Id).Order(), pots.Select(v => v.StationId).Order());
        Assert.Empty(pots[0].Contents.Intersect(pots[1].Contents).Except(["Wasser", "Milch", "Salz"]));
    }

    // Ein Herd fällt aus. Der andere Topf kocht weiter, und nach "Wiederholen" werden beide fertig.
    [Fact]
    public async Task DefaultKitchen_FaultAtOnePot_DoesNotStopTheOther()
    {
        await SendAsync(HttpMethod.Put, $"{Live}/speed", new ChangeSpeedRequest(60));
        var job = await PrepareDefaultKitchenAsync(r => r.Name is "Grießbrei" or "Couscous mit Erbsen");
        await StartAsync(job.Id, isTest: true);
        await WaitForLiveAsync(live => live.Stations.Count(s => s.Station.Kind == StationKind.Hob && s.State?.CommandId is not null) == 2);
        var broken = (await GetLiveAsync()).Stations.First(s => s.Station.Kind == StationKind.Hob).Station.Id;
        await SendAsync(HttpMethod.Post, $"{Stations}/{broken}/break", null);

        var faulted = await WaitForRunAsync(r => r.Status == RunStatus.Faulted);
        var recipe = faulted.Steps[Assert.Single(faulted.Questions).Step].RecipeName;
        var before = OthersDone(faulted);
        await WaitForRunAsync(r => OthersDone(r) > before);

        await SendAsync(HttpMethod.Post, $"{Stations}/{broken}/reset", null);
        await SendAsync(HttpMethod.Put, $"{Live}/speed", new ChangeSpeedRequest(300));
        await DecideAsync(RunDecision.Retry);
        Assert.Equal(RunStatus.Finished, (await WaitForRunAsync(r => r.Status != RunStatus.Cooking)).Status);

        int OthersDone(RunDto run) => run.Steps.Count(s => s.RecipeName != recipe && s.State == RunStepState.Done);
    }

    // Zum Zuschauen: kein Job, kein Rezept, kein Bestand nötig, und danach ist alles wie vorher. Auch der simulierte Vorrat.
    [Fact]
    public async Task Demo_CooksWithoutAJob_AndUsesNothingUp()
    {
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Run}/demo", new StartDemoRequest(), Json), HttpStatusCode.Conflict);   // noch keine Küche
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => !s.IsDevice || s.State is not null));
        var recipes = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).Count;
        var jobs = (await GetAsync<List<JobDto>>($"{Kitchen}/jobs")).Count;
        var before = await ContentsAsync();

        await SendAsync(HttpMethod.Post, $"{Run}/demo", new StartDemoRequest());
        Assert.Equal("Semolina pudding", (await GetLiveAsync(language: "en")).Run!.Steps.Last(s => s.RecipeName.StartsWith('S')).RecipeName);
        var run = await WaitForRunAsync(r => r.Status != RunStatus.Cooking);

        Assert.True(run.Status == RunStatus.Finished, $"{run.Status}: {run.Message}");
        Assert.Equal((null, "Demo", true, false), (run.JobId, run.JobName, run.IsTest, run.IsCleaning));
        Assert.Equal(before, await ContentsAsync());
        Assert.Equal((recipes, jobs), ((await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).Count, (await GetAsync<List<JobDto>>($"{Kitchen}/jobs")).Count));
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Run}/demo", new StartDemoRequest(Guid.NewGuid()), Json), HttpStatusCode.NotFound);

        async Task<List<(string, decimal)>> ContentsAsync() =>
            (await GetLiveAsync()).Stations.SelectMany(s => s.Station.Contents).Select(i => (i.ProductName, i.Amount)).Order().ToList();
    }

    // Jedes Beispiel, das zur Auswahl steht, lässt sich auch starten, ohne dass es in den eigenen Rezepten steht.
    [Fact]
    public async Task Demo_OffersEverySampleRecipe()
    {
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => !s.IsDevice || s.State is not null));
        var samples = (await _http.GetFromJsonAsync<List<DemoSampleDto>>($"{Run}/demo", Json))!;
        Assert.True(samples.Count > 5);

        foreach (var sample in samples)
        {
            await SendAsync(HttpMethod.Post, $"{Run}/demo", new StartDemoRequest(Sample: sample.Sample));
            Assert.Equal(sample.Name, (await GetLiveAsync()).Run!.JobName);
            await SendAsync(HttpMethod.Post, $"{Run}/stop", null);
        }
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Run}/demo", new StartDemoRequest(Sample: "Gibt es nicht"), Json), HttpStatusCode.NotFound);
    }

    // Auch ein eigenes Rezept lässt sich ansehen, bevor man einen Job daraus macht.
    [Fact]
    public async Task Demo_CanShowOneOfTheOwnRecipes()
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => !s.IsDevice || s.State is not null));
        var porridge = (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).First(r => r is { Name: "Grießbrei", HasMachineRecipe: true });

        await SendAsync(HttpMethod.Post, $"{Run}/demo", new StartDemoRequest(porridge.Id));

        var run = (await GetLiveAsync()).Run!;
        Assert.Equal("Grießbrei", run.JobName);
        Assert.All(run.Steps, s => Assert.Equal("Grießbrei", s.RecipeName));
    }

    // Kochen macht Geschirr schmutzig, Aufräumen bringt alles sauber zurück. Dazwischen weiß die Küche, wo jedes Stück steht.
    [Fact]
    public async Task DefaultKitchen_TidiesUpAfterCooking()
    {
        var job = await PrepareDefaultKitchenAsync(r => r.Name == "Couscous mit Erbsen");
        var before = (await GetLiveAsync()).Vessels;
        Assert.Equal((6, 6), (before.Count(v => v.Kind == VesselKind.Box), before.Count(v => v.Kind == VesselKind.Pot)));
        await AssertStatusAsync(await _http.PostAsync($"{Run}/clean", null), HttpStatusCode.Conflict);   // schon alles sauber
        await StartAsync(job.Id, isTest: true);
        Assert.Equal(RunStatus.Finished, (await WaitForRunAsync(r => r.Status != RunStatus.Cooking)).Status);

        var live = await GetLiveAsync();
        var servings = live.Stations.Where(s => s.Station.Kind == StationKind.Serving).Select(s => s.Station.Id);
        var dishwasher = live.Stations.Single(s => s.Station.Kind == StationKind.Dishwasher).Station.Id;
        Assert.Contains(Assert.Single(live.Vessels, v => v is { Kind: VesselKind.Pot, Slot: null }).StationId, servings);
        var used = live.Vessels.Where(v => v is { Kind: VesselKind.Box, Soil: not SoilLevel.Clean }).ToList();
        Assert.NotEmpty(used);
        Assert.All(used, v => Assert.Equal((dishwasher, true), (v.StationId, v.UsedAt is not null)));
        Assert.Contains(used, v => v.Contents.SequenceEqual(["Couscous"]));
        Assert.DoesNotContain(live.Vessels, v => v is { Kind: VesselKind.Box } && v.Contents.Contains("Erbsen, tiefgekühlt"));   // brauchte keine Dose

        await SendAsync(HttpMethod.Post, $"{Run}/clean", null);
        var asking = await WaitForRunAsync(r => r.Status == RunStatus.WaitingForPerson);
        Assert.Null(asking.JobId);
        Assert.Contains("leer wieder hinstellen", Assert.Single(asking.Questions).Message);
        await DecideAsync(RunDecision.Done);
        var run = await WaitForRunAsync(r => r.Status is not (RunStatus.Cooking or RunStatus.WaitingForPerson));

        Assert.True(run.Status == RunStatus.Finished, $"{run.Status}: {run.Message}");
        var after = await GetLiveAsync();
        Assert.All(after.Vessels, v => Assert.Equal((SoilLevel.Clean, true, true), (v.Soil, v.Slot is not null, v.StationId != dishwasher)));
        Assert.Equal(after.Vessels.Count, after.Vessels.DistinctBy(v => (v.StationId, v.Slot)).Count());
        Assert.Equal(JobStatus.Pending, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);
    }

    [Fact]
    public async Task Vessels_CanBeAddedWashedAndRemoved()
    {
        var cupboard = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, new StationRequest("Schrank", StationKind.Cupboard, Somewhere)));
        Assert.Equal(3, (await GetLiveAsync()).Vessels.Count);   // ein neuer Schrank bringt welche mit

        await SendAsync(HttpMethod.Post, $"{Stations}/{cupboard.Id}/vessels", new AddVesselRequest(VesselKind.Box));
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Stations}/{cupboard.Id}/vessels", new AddVesselRequest(VesselKind.Pot), Json), HttpStatusCode.Conflict);
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Stations}/{Guid.NewGuid()}/vessels", new AddVesselRequest(VesselKind.Box), Json), HttpStatusCode.NotFound);

        var added = (await GetLiveAsync()).Vessels[^1];
        Assert.Equal((4, cupboard.Id), (added.Slot, added.StationId));
        await SendAsync(HttpMethod.Post, $"{Kitchen}/vessels/{added.Id}/washed", null);
        await SendAsync(HttpMethod.Delete, $"{Kitchen}/vessels/{added.Id}", null);
        await AssertStatusAsync(await _http.DeleteAsync($"{Kitchen}/vessels/{added.Id}"), HttpStatusCode.NotFound);
        Assert.Equal(3, (await GetLiveAsync()).Vessels.Count);
    }

    [Fact]
    public async Task DefaultKitchen_ReplacesOnlyWhenAsked_AndNewStationsDockAtTheBelt()
    {
        var response = await SendAsync(HttpMethod.Post, Stations, new StationRequest("Herd", StationKind.Hob, Somewhere));
        var hob = await ReadAsync<StationDto>(response);
        await AssertStatusAsync(await _http.PostAsync($"{Stations}/{hob.Id}/dock", null), HttpStatusCode.Conflict);   // noch kein Band
        await AssertStatusAsync(await _http.PostAsync($"{Stations}/default", null), HttpStatusCode.Conflict);

        await SendAsync(HttpMethod.Post, $"{Stations}/default?replace=true", null);

        var stations = (await GetLiveAsync()).Stations.Select(s => s.Station).ToList();
        Assert.DoesNotContain(stations, s => s.Id == hob.Id);
        Assert.All(stations, s => Assert.True((s.Access?.IsConnected ?? true) && s.ReachesHob != false, s.Name));

        var shelf = new StationRequest("Regal", StationKind.Cupboard, new Placement(5, 1.7, 5, 0, 0.6, 0.6, 0.35));
        var far = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, shelf));
        Assert.Equal(BeltAccessKind.NeedsLift, far.Access!.Kind);
        var docked = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, $"{Stations}/{far.Id}/dock", null));
        Assert.Equal(BeltAccessKind.ViaLift, docked.Access!.Kind);
        await AssertStatusAsync(await _http.PostAsync($"{Stations}/{Guid.NewGuid()}/dock", null), HttpStatusCode.NotFound);
    }

    // Jeder liest die Namen in seiner Sprache, auch in der Checkliste. Gespeichert ist nur einer.
    [Fact]
    public async Task StationNames_FollowTheLanguage_AndOwnNamesStay()
    {
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        var fridge = await FindAsync("de", s => s.Kind == StationKind.FridgeFreezer);
        Assert.Equal(("Kühlschrank", "Fridge"), (fridge.Name, (await FindAsync("en", s => s.Id == fridge.Id)).Name));

        var english = (await GetLiveAsync("en")).Stations.Select(s => s.Station).ToList();
        Assert.All(english, s => Assert.False(s.Name == s.OriginalName, $"'{s.Name}' hat keinen englischen Namen"));

        // Aus der englischen Ansicht heraus verschoben: Der gespeicherte Name darf dabei nicht englisch werden.
        await SendAsync(HttpMethod.Put, $"{Stations}/{fridge.Id}", new StationRequest(null, fridge.Kind, fridge.Placement with { X = 1.8 }));
        Assert.Equal("Kühlschrank", (await FindAsync("de", s => s.Id == fridge.Id)).Name);
        await SendAsync(HttpMethod.Put, $"{Stations}/{fridge.Id}", new StationRequest("Omas Kühlschrank", fridge.Kind, fridge.Placement));
        Assert.Equal("Omas Kühlschrank", (await FindAsync("en", s => s.Id == fridge.Id)).Name);

        var hob = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, new StationRequest(null, StationKind.Hob, Somewhere)));
        Assert.Equal(("Herd", "Hob"), (hob.Name, (await FindAsync("en", s => s.Id == hob.Id)).Name));

        async Task<StationDto> FindAsync(string language, Func<StationDto, bool> condition) =>
            (await GetLiveAsync(language)).Stations.Select(s => s.Station).First(condition);
    }

    [Fact]
    public async Task StorageContents_AreCopiedFromTheRealStock_AndInventedItemsStay()
    {
        var (real, invented) = (await CreateFoodAsync(), await CreateFoodAsync());
        await AddStockAsync(real, 300);
        var response = await SendAsync(HttpMethod.Post, Stations, new StationRequest("Schrank", StationKind.Cupboard, Somewhere));
        var url = $"{Stations}/{(await ReadAsync<StationDto>(response)).Id}/contents";
        var location = (await GetAsync<List<StockEntryDto>>($"{Inventory}/stock?productId={real.Id}"))[0].StorageLocationId;
        await AssertStatusAsync(await PostAsync($"{Inventory}/stock", new AddToStockRequest(real.Id, location, 200, MeasuringUnit.Gram)), HttpStatusCode.OK, HttpStatusCode.Created);

        await SendAsync(HttpMethod.Put, $"{url}/{invented.Id}", new ChangeStoredItemRequest(1000));
        await SendAsync(HttpMethod.Put, $"{url}/{real.Id}", new ChangeStoredItemRequest(1));
        await SendAsync(HttpMethod.Post, $"{url}/copy", new CopyStockRequest(location));

        Assert.Equal((500, 1000), (await AmountAsync(real), await AmountAsync(invented)));
        await SendAsync(HttpMethod.Put, $"{url}/{real.Id}", new ChangeStoredItemRequest(0));
        Assert.Null(await AmountAsync(real));
        Assert.Equal(500, await GetFreeAsync(real.Id));

        await AssertStatusAsync(await _http.PutAsJsonAsync($"{url}/{Guid.NewGuid()}", new ChangeStoredItemRequest(1), Json), HttpStatusCode.BadRequest);
        // Reis passt ins Gewürzkarussell, aber nicht in eine Ölflasche.
        var rack = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, new StationRequest("Karussell", StationKind.SpiceRack, Somewhere)));
        var spout = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, new StationRequest("Auslauf", StationKind.Spout, Somewhere, ProductId: real.Id)));
        await SendAsync(HttpMethod.Put, $"{Stations}/{rack.Id}/contents/{real.Id}", new ChangeStoredItemRequest(50));
        await AssertStatusAsync(await _http.PutAsJsonAsync($"{Stations}/{spout.Id}/contents/{real.Id}", new ChangeStoredItemRequest(50), Json), HttpStatusCode.Conflict);
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Stations}/{rack.Id}/contents/copy", new CopyStockRequest(location), Json), HttpStatusCode.Conflict);

        var hob = await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, new StationRequest("Herd", StationKind.Hob, Somewhere)));
        await AssertStatusAsync(await _http.PutAsJsonAsync($"{Stations}/{hob.Id}/contents/{real.Id}", new ChangeStoredItemRequest(1), Json), HttpStatusCode.Conflict);

        await SendAsync(HttpMethod.Delete, Stations, null);
        Assert.Empty((await GetLiveAsync()).Stations);

        async Task<decimal?> AmountAsync(ProductDto product) => ContentOf((await GetLiveAsync()).Stations, "Schrank", product.Name);
    }

    [Fact]
    public async Task EmptyHopper_StopsAndAsks_AndRetryDosesOnlyTheRest()
    {
        var (doser, job) = await PrepareDoserAsync(capacity: 200, amount: 150);
        await StartAsync(job.Id);
        await WaitForRunAsync(r => r.Status == RunStatus.WaitingForPerson);   // "Topf hinstellen", es gibt keinen Transport

        // Mitten im Vorgang kaputt: Der Schritt schlägt fehl, bevor etwas im Topf ist.
        await SendAsync(HttpMethod.Post, $"{Stations}/{doser.Id}/break", null);
        await DecideAsync(RunDecision.Done);
        var faulted = await WaitForRunAsync(r => r.Status == RunStatus.Faulted);
        var question = Assert.Single(faulted.Questions);
        Assert.True(question.CanRetry);

        // Der Simulator meldet auf Deutsch, gestartet wurde auf Deutsch. Wer auf Englisch zuschaut, liest trotzdem Englisch.
        Assert.Equal("Gerät reagiert nicht (simulierte Störung).", question.Message);
        var english = await GetLiveAsync(language: "en");
        var translated = Assert.Single(english.Run!.Questions).Message;
        Assert.Equal("The device does not react (simulated fault).", translated);
        Assert.StartsWith("Dispense 150 g", english.Run.Steps[^1].Text);
        // Ihren Zustand schickt die Station nur alle zwei Sekunden, das Ergebnis des Befehls sofort.
        await WaitUntilAsync(async () => (await GetLiveAsync(language: "en")).Stations.Single().State?.Error == translated);

        await SendAsync(HttpMethod.Post, $"{Stations}/{doser.Id}/reset", null);
        await DecideAsync(RunDecision.Retry);
        var run = await WaitForRunAsync(r => r.Status is RunStatus.Finished or RunStatus.Faulted);

        Assert.Equal(RunStatus.Finished, run.Status);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.Single().State!.Level == 50);
    }

    // Zum Ausprobieren der Küche. Der Job bleibt geplant, und niemandem fehlen danach Zutaten.
    [Fact]
    public async Task TestRun_ChangesNeitherTheJobNorTheStock()
    {
        var (doser, job) = await PrepareDoserAsync(capacity: 200, amount: 150);
        var before = await GetFreeAsync(doser.ProductId!.Value);
        await StartAsync(job.Id, isTest: true);
        await WaitForRunAsync(r => r.Status == RunStatus.WaitingForPerson);
        await DecideAsync(RunDecision.Done);

        var run = await WaitForRunAsync(r => r.Status is RunStatus.Finished or RunStatus.Faulted);

        Assert.Equal((RunStatus.Finished, true), (run.Status, run.IsTest));
        Assert.Equal(JobStatus.Pending, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);
        Assert.Equal(before, await GetFreeAsync(doser.ProductId!.Value));
        Assert.All((await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!.Steps, s => Assert.Equal(RunStepState.Open, s.State));
    }

    [Fact]
    public async Task Stop_LeavesTheJobRunning_SoThatLossesCanBeEntered()
    {
        var (_, job) = await PrepareDoserAsync(capacity: 200, amount: 150);
        await StartAsync(job.Id);

        // Umbauen geht jetzt nicht.
        var id = (await GetLiveAsync()).Stations.Single().Station.Id;
        await AssertStatusAsync(await _http.DeleteAsync($"{Stations}/{id}"), HttpStatusCode.Conflict);

        await SendAsync(HttpMethod.Post, $"{Run}/stop", null);

        Assert.Equal(RunStatus.Stopped, (await GetLiveAsync()).Run!.Status);
        Assert.Contains((await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!.Steps, s => s.State != RunStepState.Open);
        Assert.Equal(JobStatus.Running, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);
        await AssertStatusAsync(await _http.PostAsJsonAsync($"{Kitchen}/jobs/{job.Id}/fail", new FailJobRequest([]), Json), HttpStatusCode.OK);
    }

    // Die Station verschwindet mitten im Dosieren. Niemand weiß, wie viel im Topf ist, also darf nichts wiederholt werden.
    [Fact]
    public async Task StationGoesSilentWhileDosing_CannotBeRetried()
    {
        await SendAsync(HttpMethod.Put, $"{Live}/speed", new ChangeSpeedRequest(1));
        var (_, job) = await PrepareDoserAsync(capacity: 2000, amount: 1500);   // dauert 150 Sekunden
        await StartAsync(job.Id);
        await WaitForRunAsync(r => r.Status == RunStatus.WaitingForPerson);
        await DecideAsync(RunDecision.Done);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.Single().State?.CommandId is not null);

        await _simulator.StopAsync(CancellationToken.None);

        var run = await WaitForRunAsync(r => r.Status == RunStatus.Faulted);
        var question = Assert.Single(run.Questions);
        Assert.False(question.CanRetry);
        Assert.Contains("meldet sich nicht mehr", question.Message);
    }

    // Der Weg einer echten Fehlersuche: Das Band schweigt, schuld ist der ESP32, an dem es hängt.
    [Fact]
    public async Task CrashedController_IsNamedBeforeCooking_AndResetHelps()
    {
        var job = await PrepareDefaultKitchenAsync(r => r.Name == "Couscous mit Erbsen");
        var stations = (await GetLiveAsync()).Stations;
        var controller = stations.Single(s => s.Station.Name == "ESP32 Band & Aufzug").Station;
        var belt = stations.Single(s => s.Station.Kind == StationKind.Transporter);
        Assert.Equal(controller.Id, belt.Station.ControllerId);
        Assert.Equal(belt.Station.Wires.Select(w => w.Signal).Order(), belt.State!.Signals!.Keys.Order());

        await SendAsync(HttpMethod.Post, $"{Stations}/{controller.Id}/break", null);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.Single(s => s.Station.Id == belt.Station.Id).State is null);

        var problems = (await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!.Problems;
        Assert.Contains("'Band' meldet sich nicht. Läuft die Steuerung 'ESP32 Band & Aufzug'?", problems);

        await SendAsync(HttpMethod.Post, $"{Stations}/{controller.Id}/reset", null);
        await WaitUntilAsync(async () =>
            (await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!.Problems.Count == 0);
    }

    // Die Nachrichten kommen mit zurück, damit man sieht, was ein eigenes Gerät verstehen muss.
    [Fact]
    public async Task SinglePart_CanBeTested_ButHeatCannot()
    {
        var mixer = await CreateStationAsync(new StationRequest("Rührer", StationKind.Mixer, Somewhere));
        var hob = await CreateStationAsync(new StationRequest("Herd", StationKind.Hob, Somewhere));
        Assert.Equal([Signal.MotorSpeed], mixer.TestableParts);
        Assert.Empty(hob.TestableParts);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => s.State is not null));

        var test = await ReadAsync<StationTestDto>(await TestAsync(mixer.Id, Signal.MotorSpeed));
        Assert.True(test.Succeeded, test.Error);
        Assert.EndsWith($"{mixer.Id}/command", test.Topic);
        Assert.Contains("\"action\":\"Test\"", test.Sent);
        Assert.Contains("\"part\":\"MotorSpeed\"", test.Sent);
        Assert.Contains("\"succeeded\":true", test.Received);

        await AssertStatusAsync(await TestAsync(hob.Id, Signal.Heater), HttpStatusCode.Conflict);
        await AssertStatusAsync(await TestAsync(mixer.Id, Signal.MotorSpeed, seconds: 11), HttpStatusCode.BadRequest);
        await AssertStatusAsync(await TestAsync(Guid.NewGuid(), Signal.MotorSpeed), HttpStatusCode.NotFound);

        Task<HttpResponseMessage> TestAsync(Guid id, Signal part, int seconds = 1) =>
            _http.PostAsJsonAsync($"{Stations}/{id}/test", new TestStationRequest(part, seconds), Json);
    }

    [Fact]
    public async Task Wires_CanBeChangedOverTheApi_AndFollowTheController()
    {
        var controller = await CreateStationAsync(new StationRequest("ESP32", StationKind.Controller, Somewhere));
        var hob = await CreateStationAsync(new StationRequest("Herd", StationKind.Hob, Somewhere));
        var hobUrl = $"{Stations}/{hob.Id}";

        await SendAsync(HttpMethod.Put, $"{hobUrl}/controller", new ConnectStationRequest(controller.Id));
        await SendAsync(HttpMethod.Put, $"{hobUrl}/wires/Heater", new ChangePinRequest(27));

        var connected = await FindAsync();
        var heater = connected.Wires.Single(w => w.Signal == Signal.Heater);
        Assert.Equal((27, PinMode.Output), (heater.Pin, heater.Mode));
        Assert.DoesNotContain(27, heater.FreePins);
        Assert.Contains(4, heater.FreePins);

        // Umstellen geht nur an der Steuerung, und dann für alles, was daran hängt.
        await AssertStatusAsync(await _http.PutAsJsonAsync(hobUrl,
            new StationRequest("Herd", StationKind.Hob, Somewhere, IsSimulated: false), Json), HttpStatusCode.Conflict);
        await SendAsync(HttpMethod.Put, $"{Stations}/{controller.Id}", new StationRequest("ESP32", StationKind.Controller, Somewhere, IsSimulated: false));
        Assert.False((await FindAsync()).IsSimulated);
        Assert.Equal(1, (await GetLiveAsync()).Speed);

        await SendAsync(HttpMethod.Delete, $"{Stations}/{controller.Id}", null);
        Assert.Empty((await FindAsync()).Wires);
        await AssertStatusAsync(await _http.PutAsJsonAsync($"{Stations}/{Guid.NewGuid()}/controller", new ConnectStationRequest(null), Json), HttpStatusCode.NotFound);

        async Task<StationDto> FindAsync() => (await GetLiveAsync()).Stations.Single(s => s.Station.Id == hob.Id).Station;
    }

    [Fact]
    public async Task UnpreparedKitchen_DoesNotStart_AndTheJobStaysPlanned()
    {
        var (_, job) = await PrepareDoserAsync(capacity: 100, amount: 150);

        var response = await _http.PostAsJsonAsync(Run, new StartRunRequest(job.Id), Json);

        await AssertStatusAsync(response, HttpStatusCode.Conflict);
        Assert.Contains("100 von 150", await response.Content.ReadAsStringAsync());
        Assert.Equal(JobStatus.Pending, (await GetAsync<JobDto>($"{Kitchen}/jobs/{job.Id}")).Status);

        // Dasselbe steht schon vorher in der Checkliste.
        var plan = (await _http.GetFromJsonAsync<JobPlanDto>($"{Kitchen}/jobs/{job.Id}/plan", Json))!;
        Assert.Contains("100 von 150", Assert.Single(plan.Problems));
        Assert.Equal(["Topf zu 'Reis' stellen", "150 g"], plan.Steps.Select(s => s.StationId is null ? s.Text : s.Text[..5]));
        Assert.All(plan.Steps, s => Assert.Equal(RunStepState.Open, s.State));
    }

    [Fact]
    public async Task RealDevice_SwitchesFastForwardOff()
    {
        var hob = new StationRequest("Herd", StationKind.Hob, new Placement(0, 0, 0, 0, 1, 1, 1), IsSimulated: false);
        await SendAsync(HttpMethod.Post, Stations, hob);

        Assert.Equal(1, (await GetLiveAsync()).Speed);
        await AssertStatusAsync(await _http.PutAsJsonAsync($"{Live}/speed", new ChangeSpeedRequest(60), Json), HttpStatusCode.Conflict);
    }

    // ---- Hilfen ----

    private static readonly Placement Somewhere = new(0, 0, 0, 0, 1, 1, 1);

    private static decimal? ContentOf(IReadOnlyList<LiveStationDto> stations, string station, string product) =>
        stations.Single(s => s.Station.Name == station).Station.Contents.SingleOrDefault(i => i.ProductName == product)?.Amount;

    private Task<ProductDto> CreateFoodAsync() =>
        CreateAsync<ProductDto>($"{Inventory}/products", new CreateProductRequest(Unique("Reis"), MeasuringUnit.Gram,
            new FoodDetailsInput(FoodCategory.Grain, DietType.Vegan, [], DosingKind.Granular)));

    // Standardküche und ein Job mit den passenden Beispielrezepten, jedes für seine übliche Zahl an Portionen.
    private async Task<JobDto> PrepareDefaultKitchenAsync(Func<RecipeSummaryDto, bool> filter)
    {
        await AssertStatusAsync(await Http.PostAsync("/api/dev/seed", null), HttpStatusCode.OK);
        await SendAsync(HttpMethod.Post, $"{Stations}/default", null);
        var recipes = new List<RecipeSummaryDto>();
        foreach (var recipe in (await GetAsync<List<RecipeSummaryDto>>($"{Kitchen}/recipes")).Where(filter))
            if ((await GetAsync<RecipeDto>($"{Kitchen}/recipes/{recipe.Id}")).Creator == "Seed")   // andere Tests legen auch welche an
                recipes.Add(recipe);
        Assert.NotEmpty(recipes);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => !s.IsDevice || s.State is not null));
        return await CreateAsync<JobDto>($"{Kitchen}/jobs",
            new CreateJobRequest("Test", null, DateTimeOffset.UtcNow, recipes.Select(r => new JobItemInput(r.Id, r.Servings)).ToList()));
    }

    // Ein Dosierer und ein Job, dessen einziger Schritt daraus dosiert.
    private async Task<(StationDto Doser, JobDto Job)> PrepareDoserAsync(decimal capacity, decimal amount)
    {
        var rice = await CreateFoodAsync();
        await AddStockAsync(rice, 5000);
        var recipe = await CreateAsync<RecipeDto>($"{Kitchen}/recipes", new CreateRecipeRequest(Unique("Reis"), null, 1, "Test",
            [new IngredientInput(rice.Id, amount, MeasuringUnit.Gram, null)],
            [new CookingStepInput("Reis zugeben", null, TimeSpan.Zero, [new StepIngredientInput(0, amount)])]));
        await ReadAsync<RecipeDto>(await Http.PutAsJsonAsync($"{Kitchen}/recipes/{recipe.Id}/machine", new SaveMachineRecipeRequest(recipe.Revision,
            [new MachineStepInput(MachineStepKind.Dose, RecipeStep: 1, ProductId: rice.Id, Amount: amount, Unit: MeasuringUnit.Gram)]), Json));

        var response = await SendAsync(HttpMethod.Post, Stations,
            new StationRequest("Reis", StationKind.Doser, new Placement(0, 0, 0, 0, 1, 1, 1), ProductId: rice.Id, Capacity: capacity));
        var doser = await ReadAsync<StationDto>(response);
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.Single().State is not null);
        return (doser, await CreateJobAsync((recipe, 1)));
    }

    private async Task<decimal> GetFreeAsync(Guid productId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IStockService>().GetFreeAmountsAsync([productId]))[productId];
    }

    private async Task StartAsync(Guid jobId, bool isTest = false)
    {
        await WaitUntilAsync(async () => (await GetLiveAsync()).Stations.All(s => !s.IsDevice || s.State is not null));
        await SendAsync(HttpMethod.Post, Run, new StartRunRequest(jobId, isTest));
    }

    private async Task DecideAsync(RunDecision decision) =>
        await SendAsync(HttpMethod.Post, $"{Run}/decision", new RunDecisionRequest((await GetLiveAsync()).Run!.Questions[0].Step, decision));

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body)
    {
        var response = await _http.SendAsync(new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: Json)
        });
        await AssertStatusAsync(response, HttpStatusCode.OK, HttpStatusCode.NoContent);
        return response;
    }

    private async Task<KitchenLiveDto> GetLiveAsync(string language = "de")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Live) { Headers = { { "Accept-Language", language } } };
        return await ReadAsync<KitchenLiveDto>(await _http.SendAsync(request));
    }

    private Task<RunDto> WaitForRunAsync(Func<RunDto, bool> condition) => WaitForLiveAsync(live => condition(live.Run!));

    private async Task<RunDto> WaitForLiveAsync(Func<KitchenLiveDto, bool> condition)
    {
        RunDto? run = null;
        await WaitUntilAsync(async () => await GetLiveAsync() is var live && (run = live.Run) is not null && condition(live),
            () => $"{run?.Status}: {run?.Message} {string.Join(" | ", run?.Questions.Select(q => q.Message) ?? [])}");
        return run!;
    }

    private async Task<StationDto> CreateStationAsync(StationRequest request) =>
        await ReadAsync<StationDto>(await SendAsync(HttpMethod.Post, Stations, request));

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, Func<string>? describe = null)
    {
        for (var i = 0; i < 300; i++)
        {
            if (await condition())
                return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Nach 30 Sekunden nicht eingetreten. {describe?.Invoke()}");
    }
}
