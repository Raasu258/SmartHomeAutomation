using SmartHomeAutomation.Api.Mqtt;

namespace SmartHomeAutomation.Api.HomeAssistant;

// Meldet Home Assistant regelmäßig den aktuellen Stand. Nur in diese Richtung: Bestand und Rezepte gehören dieser App,
// Home Assistant zeigt an und benachrichtigt. Will es etwas ändern, ruft es die HTTP-Api mit einem API-Key auf.
//
// Bewusst im Takt statt bei jeder Änderung: So muss kein Service wissen, dass es Home Assistant gibt, und nach einem
// Ausfall stimmt alles von selbst wieder.
internal sealed class HomeAssistantPublisher(
    MqttConnection mqtt, IServiceScopeFactory scopes, ILogger<HomeAssistantPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);   // solange noch keine Verbindung steht

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (mqtt.IsConnected)
                await TryPublishAsync(stoppingToken);
            await Task.Delay(mqtt.IsConnected ? Interval : RetryInterval, stoppingToken);
        }
    }

    private async Task TryPublishAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            foreach (var sensor in await scope.ServiceProvider.GetRequiredService<HomeAssistantSensors>().GetAllAsync(ct))
            {
                await mqtt.PublishAsync(sensor.DiscoveryTopic, sensor.DiscoveryPayload, retain: true, ct);
                await mqtt.PublishAsync(sensor.StateTopic, sensor.StatePayload, retain: true, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Wie im ProductPurgeWorker: Der nächste Takt versucht es wieder.
            logger.LogError(ex, "Meldung an Home Assistant fehlgeschlagen.");
        }
    }
}
