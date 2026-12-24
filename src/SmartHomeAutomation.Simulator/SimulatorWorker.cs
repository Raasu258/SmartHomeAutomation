using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Protocol;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Simulator.Model;

namespace SmartHomeAutomation.Simulator;

// Verbindet die SimulatedKitchen mit dem MQTT-Broker: Bauplan und Befehle herein, Zustand und Ergebnisse hinaus.
internal sealed class SimulatorWorker : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan StateInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ReconnectInterval = TimeSpan.FromSeconds(3);

    // Nach einer langen Pause (Laptop zugeklappt) nicht alles auf einmal nachholen.
    private static readonly TimeSpan MaxTick = TimeSpan.FromSeconds(1);

    private readonly SimulatedKitchen _kitchen = new();
    private readonly Lock _lock = new();   // Nachrichten kommen auf einem anderen Thread an als der Takt
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private readonly MqttClientOptions _options;
    private readonly ILogger<SimulatorWorker> _logger;
    private int _speed = 1;

    public SimulatorWorker(SimulatorSettings settings, ILogger<SimulatorWorker> logger)
    {
        _logger = logger;
        var options = new MqttClientOptionsBuilder().WithTcpServer(settings.Host, settings.Port);
        if (!string.IsNullOrWhiteSpace(settings.Username))
            options.WithCredentials(settings.Username, settings.Password);
        _options = options.Build();

        _client.ApplicationMessageReceivedAsync += message =>
        {
            OnMessage(message.ApplicationMessage.Topic, message.ApplicationMessage.ConvertPayloadToString() ?? "");
            return Task.CompletedTask;
        };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _client.ConnectAsync(_options, stoppingToken);
                foreach (var topic in new[] { StationTopics.Layout, StationTopics.AnyCommand, StationTopics.ControllerStatus })
                    await _client.SubscribeAsync(topic, MqttQualityOfServiceLevel.AtLeastOnce, stoppingToken);
                _logger.LogInformation("Simulator verbunden.");
                await RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning("Keine Verbindung zum MQTT-Broker, versuche es weiter: {Reason}", ex.Message);
            }

            // Ohne Steuerung heizt nichts weiter. Die wichtigste Regel für jedes echte Gerät.
            lock (_lock)
                _kitchen.StopAll();
            await Task.Delay(ReconnectInterval, stoppingToken);
        }
    }

    // Läuft, solange die Verbindung steht.
    private async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Tick);
        var last = Stopwatch.GetTimestamp();
        var sinceState = StateInterval;

        while (_client.IsConnected && await timer.WaitForNextTickAsync(ct))
        {
            var elapsed = Stopwatch.GetElapsedTime(last);
            last = Stopwatch.GetTimestamp();
            sinceState += elapsed;
            if (elapsed > MaxTick)
                elapsed = MaxTick;

            IReadOnlyList<(Guid StationId, StationResult Result)> results;
            IReadOnlyDictionary<Guid, StationState>? states = null;
            lock (_lock)
            {
                _kitchen.Advance(elapsed * _speed);
                results = _kitchen.TakeResults();
                if (sinceState >= StateInterval)
                    states = _kitchen.GetStates();
            }

            // Erst das Ergebnis, dann der Zustand: Sonst sähe es so aus, als hätte die Station den Befehl vergessen.
            foreach (var (id, result) in results)
                await PublishAsync(StationTopics.Result(id), result, ct);
            if (states is null)
                continue;
            foreach (var (id, state) in states)
                await PublishAsync(StationTopics.State(id), state, ct);
            sinceState = TimeSpan.Zero;
        }
    }

    private void OnMessage(string topic, string payload)
    {
        try
        {
            lock (_lock)
            {
                if (topic == StationTopics.ControllerStatus)
                {
                    if (payload == "offline")
                        _kitchen.StopAll();
                }
                else if (topic == StationTopics.Layout)
                {
                    var layout = Read<KitchenLayout>(payload);
                    _speed = Math.Max(1, layout.Speed);
                    _kitchen.Apply(layout);
                }
                else if (StationTopics.StationIdOf(topic) is { } id)
                {
                    _kitchen.Receive(id, Read<StationCommand>(payload));
                }
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning("Nachricht unter {Topic} nicht verstanden: {Reason}", topic, ex.Message);
        }
    }

    private Task PublishAsync(string topic, object payload, CancellationToken ct) =>
        _client.PublishStringAsync(topic, JsonSerializer.Serialize(payload, StationTopics.Json),
            MqttQualityOfServiceLevel.AtLeastOnce, retain: false, ct);

    private static T Read<T>(string payload) =>
        JsonSerializer.Deserialize<T>(payload, StationTopics.Json) ?? throw new JsonException("Leere Nachricht.");

    public override void Dispose()
    {
        _client.Dispose();
        base.Dispose();
    }
}
