using System.Text.Json;
using System.Text.Json.Serialization;
using MQTTnet;
using MQTTnet.Protocol;

namespace SmartHomeAutomation.Api.Mqtt;

// Hält die eine Verbindung zum MQTT-Broker offen und verbindet nach einem Ausfall von selbst neu.
//
// MQTT in drei Sätzen: Alle reden nur mit dem Broker, nie direkt miteinander. Man veröffentlicht Nachrichten unter einem
// Thema ("smarthome/shopping_list"), und wer das Thema abonniert hat, bekommt sie. "Retained" heißt, der Broker merkt sich
// die letzte Nachricht: Wer später dazukommt (Home Assistant nach einem Neustart), sieht sofort den aktuellen Stand.
internal sealed class MqttConnection : BackgroundService
{
    // Hier steht "online" oder "offline". Stürzt die Api ab, schreibt der Broker selbst "offline" (Last Will).
    public const string StatusTopic = "smarthome/status";

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private readonly MqttClientOptions _options;
    private readonly MqttSettings _settings;
    private readonly ILogger<MqttConnection> _logger;
    private bool _failureLogged;

    public MqttConnection(MqttSettings settings, ILogger<MqttConnection> logger)
    {
        _settings = settings;
        _logger = logger;

        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port)
            .WithWillTopic(StatusTopic)
            .WithWillPayload("offline")
            .WithWillRetain();
        if (!string.IsNullOrWhiteSpace(settings.Username))
            options.WithCredentials(settings.Username, settings.Password);
        _options = options.Build();
    }

    public bool IsConnected => _client.IsConnected;

    // Als JSON, Enums als Text wie in der HTTP-Api. Ohne Verbindung geht die Nachricht verloren: Alle Aufrufer
    // schicken ihren Stand regelmäßig neu, eine Warteschlange würde nur Veraltetes nachliefern.
    public async Task PublishAsync(string topic, object payload, bool retain, CancellationToken ct = default)
    {
        if (IsConnected)
            await SendAsync(topic, JsonSerializer.Serialize(payload, Json), retain, ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);
        do
        {
            if (!IsConnected)
                await TryConnectAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TryConnectAsync(CancellationToken ct)
    {
        try
        {
            await _client.ConnectAsync(_options, ct);
            await SendAsync(StatusTopic, "online", retain: true, ct);
            _failureLogged = false;
            _logger.LogInformation("Mit MQTT-Broker {Host}:{Port} verbunden.", _settings.Host, _settings.Port);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Nur einmal melden, sonst steht bei ausgeschaltetem Broker alle fünf Sekunden dieselbe Zeile im Log.
            if (!_failureLogged)
                _logger.LogWarning("MQTT-Broker {Host}:{Port} nicht erreichbar, versuche es weiter: {Reason}",
                    _settings.Host, _settings.Port, ex.Message);
            _failureLogged = true;
        }
    }

    // AtLeastOnce: Der Broker bestätigt den Empfang.
    private Task SendAsync(string topic, string payload, bool retain, CancellationToken ct) =>
        _client.PublishStringAsync(topic, payload, MqttQualityOfServiceLevel.AtLeastOnce, retain, ct);

    // Beim geordneten Beenden gibt es keinen Last Will, deshalb selbst abmelden.
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (IsConnected)
        {
            await SendAsync(StatusTopic, "offline", retain: true, cancellationToken);
            await _client.DisconnectAsync(cancellationToken: cancellationToken);
        }
    }

    public override void Dispose()
    {
        _client.Dispose();
        base.Dispose();
    }
}
