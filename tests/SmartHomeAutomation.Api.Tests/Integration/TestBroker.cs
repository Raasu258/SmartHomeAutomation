using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using MQTTnet;
using MQTTnet.Server;

namespace SmartHomeAutomation.Api.Tests.Integration;

// Ein kleiner MQTT-Broker im Testprozess. Merkt sich zu jedem Thema die letzte Nachricht.
internal sealed class TestBroker : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, string> _messages = new();
    private MqttServer _server = null!;

    public int Port { get; } = FreePort();

    public static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public static async Task<TestBroker> StartAsync()
    {
        var broker = new TestBroker();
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
