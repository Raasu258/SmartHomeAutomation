using System.Net;
using System.Text.Json;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.Api.Tests.Integration;

public class HomeAssistantTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task PublishesSensors_ThatHomeAssistantFindsByItself()
    {
        await using var broker = await TestBroker.StartAsync();
        var text = Unique("Batterien");
        await CreateAsync<ShoppingItemDto>($"{Kitchen}/shopping-list", new AddShoppingItemRequest(text));
        var milk = await CreateFoodAsync("Milch");
        await AddStockAsync(milk, 250, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));

        await using var app = Api.With(("Mqtt:Host", "127.0.0.1"), ("Mqtt:Port", broker.Port.ToString()));
        app.CreateClient();

        Assert.Equal("online", await broker.WaitForAsync("smarthome/status"));

        // Ankündigung und Wert gehören zusammen: Die Ankündigung nennt das Thema, unter dem der Wert steht.
        var config = JsonDocument.Parse(await broker.WaitForAsync("homeassistant/sensor/smarthome/shopping_list/config")).RootElement;
        Assert.Equal("smarthome_shopping_list", config.GetProperty("unique_id").GetString());
        Assert.False(config.TryGetProperty("device_class", out _));   // null wäre für Home Assistant ein Fehler
        var list = JsonDocument.Parse(await broker.WaitForAsync(config.GetProperty("state_topic").GetString()!)).RootElement;
        Assert.True(list.GetProperty("state").GetInt32() > 0);
        Assert.Contains(text, list.GetProperty("attributes").GetProperty("text").GetString());

        var expiring = JsonDocument.Parse(await broker.WaitForAsync("smarthome/expiring")).RootElement;
        Assert.Contains($"250 g {milk.Name}", expiring.GetProperty("attributes").GetProperty("text").GetString());

        // Die letzten Sensoren der Runde. Ihr Wert ist ein Zeitpunkt, ein Wort oder null.
        await broker.WaitForAsync("smarthome/next_job");
        await broker.WaitForAsync("smarthome/cooking");
    }

    [Fact]
    public async Task ApiWithoutBroker_StillWorks()
    {
        await using var app = Api.With(("Mqtt:Host", "127.0.0.1"), ("Mqtt:Port", TestBroker.FreePort().ToString()));

        await AssertStatusAsync(await app.CreateClient().GetAsync("/api/health"), HttpStatusCode.OK);
    }
}
