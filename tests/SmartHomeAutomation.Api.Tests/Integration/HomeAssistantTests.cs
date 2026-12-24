using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using MQTTnet;
using MQTTnet.Server;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Startet einen kleinen MQTT-Broker im Testprozess und schaut nach, was dort ankommt.
public class HomeAssistantTests(ApiFixture api) : ApiTest(api)
{
    [Fact]
    public async Task PublishesSensors_ThatHomeAssistantFindsByItself()
    {
        await using var broker = await Broker.StartAsync();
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

        // Der letzte Sensor der Runde. Sein Wert ist ein Zeitpunkt oder null.
        await broker.WaitForAsync("smarthome/next_job");
    }

    [Fact]
    public async Task ApiWithoutBroker_StillWorks()
    {
        await using var app = Api.With(("Mqtt:Host", "127.0.0.1"), ("Mqtt:Port", FreePort().ToString()));

        await AssertStatusAsync(await app.CreateClient().GetAsync("/api/health"), HttpStatusCode.OK);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class Broker : IAsyncDisposable
    {
        private readonly ConcurrentDictionary<string, string> _messages = new();
        private MqttServer _server = null!;

        public int Port { get; } = FreePort();

        public static async Task<Broker> StartAsync()
        {
            var broker = new Broker();
            broker._server = new MqttServerFactory().CreateMqttServer(new MqttServerOptionsBuilder()
                .WithDefaultEndpoint().WithDefaultEndpointBoundIPAddress(IPAddress.Loopback).WithDefaultEndpointPort(broker.Port).Build());
            broker._server.InterceptingPublishAsync += e =>
            {
                broker._messages[e.ApplicationMessage.Topic] = e.ApplicationMessage.ConvertPayloadToString();
                return Task.CompletedTask;
            };
            await broker._server.StartAsync();
            return broker;
        }

        public async Task<string> WaitForAsync(string topic)
        {
            for (var i = 0; i < 100; i++)
            {
                if (_messages.TryGetValue(topic, out var payload))
                    return payload;
                await Task.Delay(100);
            }
            throw new TimeoutException($"Nichts unter '{topic}'. Angekommen: {string.Join(", ", _messages.Keys)}");
        }

        public async ValueTask DisposeAsync()
        {
            await _server.StopAsync();
            _server.Dispose();
        }
    }
}
