using System.Collections.Concurrent;
using System.Text.Json;
using SmartHomeAutomation.Api.Mqtt;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Api.Stations;

// Spricht mit den Stationen über MQTT. Themen und Nachrichten: Kitchen.Contracts/Stations/StationMessages.cs.
//
// Schickt nebenbei den Bauplan im Takt, wie der HomeAssistantPublisher: So muss kein Service daran denken, und nach
// einem Ausfall stimmt er von selbst wieder.
internal sealed class MqttStationGateway : BackgroundService, IStationGateway
{
    private static readonly TimeSpan LayoutInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(250);

    // Stationen melden sich alle zwei Sekunden. Wer viermal fehlt, gilt als weg.
    private static readonly TimeSpan SilentAfter = TimeSpan.FromSeconds(8);

    // So lange darf es dauern, bis eine Station in ihrem Zustand zeigt, dass sie einen neuen Befehl hat.
    private static readonly TimeSpan PickUpTime = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<Guid, (StationState State, DateTime At)> _states = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<StationResult>> _waiting = new();
    private readonly MqttConnection _mqtt;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<MqttStationGateway> _logger;

    public MqttStationGateway(MqttConnection mqtt, IServiceScopeFactory scopes, ILogger<MqttStationGateway> logger)
    {
        (_mqtt, _scopes, _logger) = (mqtt, scopes, logger);
        mqtt.Subscribe(StationTopics.AnyState, OnState);
        mqtt.Subscribe(StationTopics.AnyResult, OnResult);
    }

    public bool IsConnected => _mqtt.IsConnected;

    public StationState? GetState(Guid stationId) =>
        _states.TryGetValue(stationId, out var last) && DateTime.UtcNow - last.At < SilentAfter ? last.State : null;

    public async Task<StationResult> ExecuteAsync(Guid stationId, StationCommand command, CancellationToken ct = default)
    {
        // Erst auf die Antwort einstellen, dann schicken: Sie könnte sofort kommen.
        var answer = new TaskCompletionSource<StationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting[command.Id] = answer;
        try
        {
            var sentAt = DateTime.UtcNow;
            await SendAsync(stationId, command, ct);

            while (await Task.WhenAny(answer.Task, Task.Delay(CheckInterval, ct)) != answer.Task)
            {
                ct.ThrowIfCancellationRequested();
                if (GetState(stationId) is null)
                    return new StationResult(command.Id, false, Mark("Die Station meldet sich nicht mehr."));

                // Neu gestartet: Sie meldet sich, weiß aber nichts mehr von dem Befehl.
                if (_states.TryGetValue(stationId, out var last) && last.At > sentAt + PickUpTime && last.State.CommandId != command.Id
                    && !answer.Task.IsCompleted)
                    return new StationResult(command.Id, false, Mark("Die Station hat den Befehl verloren."));
            }
            return await answer.Task;
        }
        finally
        {
            _waiting.TryRemove(command.Id, out _);
        }
    }

    // Nicht retained: Ein Gerät, das morgen eingeschaltet wird, soll nicht den Befehl von heute ausführen.
    public Task SendAsync(Guid stationId, StationCommand command, CancellationToken ct = default) =>
        _mqtt.PublishTextAsync(StationTopics.Command(stationId), JsonSerializer.Serialize(command, StationTopics.Json), retain: false, ct);

    public Task StopAllAsync(CancellationToken ct = default) =>
        Task.WhenAll(_states.Keys.Select(id => SendAsync(id, StationCommand.New(StationAction.Stop), ct)));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(LayoutInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!IsConnected)
                continue;
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                var layout = await scope.ServiceProvider.GetRequiredService<IStationService>().GetLayoutAsync(stoppingToken);
                await _mqtt.PublishTextAsync(
                    StationTopics.Layout, JsonSerializer.Serialize(layout, StationTopics.Json), retain: true, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Bauplan konnte nicht an die Stationen geschickt werden.");
            }
        }
    }

    private void OnState(string topic, string payload)
    {
        if (StationTopics.StationIdOf(topic) is { } id)
            _states[id] = (Read<StationState>(payload), DateTime.UtcNow);
    }

    private void OnResult(string topic, string payload)
    {
        var result = Read<StationResult>(payload);
        if (_waiting.TryGetValue(result.CommandId, out var answer))
            answer.TrySetResult(result);
    }

    private static T Read<T>(string payload) =>
        JsonSerializer.Deserialize<T>(payload, StationTopics.Json) ?? throw new JsonException("Leere Nachricht.");
}
