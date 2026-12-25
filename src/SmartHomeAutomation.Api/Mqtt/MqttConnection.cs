using System.Text.Json;
using System.Text.Json.Serialization;
using MQTTnet;
using MQTTnet.Protocol;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Api.Mqtt;

// Hält die eine Verbindung zum MQTT-Broker offen und verbindet nach einem Ausfall von selbst neu.
//
// MQTT in drei Sätzen: Alle reden nur mit dem Broker, nie direkt miteinander. Man veröffentlicht Nachrichten unter einem
// Thema ("smarthome/shopping_list"), und wer das Thema abonniert hat, bekommt sie. "Retained" heißt, der Broker merkt sich
// die letzte Nachricht: Wer später dazukommt (Home Assistant nach einem Neustart), sieht sofort den aktuellen Stand.
internal sealed class MqttConnection : BackgroundService
{
    // Hier steht "online" oder "offline". Stürzt die Api ab, schreibt der Broker selbst "offline" (Last Will).
    // Auch die Küchenstationen achten darauf und schalten bei "offline" ab.
    public const string StatusTopic = StationTopics.ControllerStatus;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private readonly MqttClientOptions _options;
    private readonly MqttSettings _settings;
    private readonly ILogger<MqttConnection> _logger;
    private readonly List<(string Filter, Action<string, string> Handler)> _subscriptions = [];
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

        _client.ApplicationMessageReceivedAsync += message =>
        {
            Dispatch(message.ApplicationMessage.Topic, message.ApplicationMessage.ConvertPayloadToString() ?? "");
            return Task.CompletedTask;
        };
    }

    public bool IsConnected => _client.IsConnected;

    // Als JSON, Enums als Text wie in der HTTP-Api. Ohne Verbindung geht die Nachricht verloren: Alle Aufrufer
    // schicken ihren Stand regelmäßig neu, eine Warteschlange würde nur Veraltetes nachliefern.
    public async Task PublishAsync(string topic, object payload, bool retain, CancellationToken ct = default)
    {
        await PublishTextAsync(topic, JsonSerializer.Serialize(payload, Json), retain, ct);
    }

    public async Task PublishTextAsync(string topic, string payload, bool retain, CancellationToken ct = default)
    {
        if (IsConnected)
            await SendAsync(topic, payload, retain, ct);
    }

    // Nur im Konstruktor eines Hintergrunddienstes aufrufen, also bevor die Verbindung steht. Abonniert wird bei jedem
    // Verbinden neu, denn der Broker vergisst Abos beim Trennen. handler bekommt Thema und Inhalt.
    public void Subscribe(string filter, Action<string, string> handler) => _subscriptions.Add((filter, handler));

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
            foreach (var (filter, _) in _subscriptions)
                await _client.SubscribeAsync(filter, MqttQualityOfServiceLevel.AtLeastOnce, ct);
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

    private void Dispatch(string topic, string payload)
    {
        foreach (var (filter, handler) in _subscriptions)
        {
            if (MqttTopicFilterComparer.Compare(topic, filter) != MqttTopicFilterCompareResult.IsMatch)
                continue;
            try
            {
                handler(topic, payload);
            }
            catch (Exception ex)
            {
                // Eine kaputte Nachricht darf nicht die ganze Verbindung lahmlegen.
                _logger.LogWarning("MQTT-Nachricht unter {Topic} nicht verstanden: {Reason}", topic, ex.Message);
            }
        }
    }

    // AtLeastOnce: Der Broker bestätigt den Empfang.
    private Task SendAsync(string topic, string payload, bool retain, CancellationToken ct) =>
        _client.PublishStringAsync(topic, payload, MqttQualityOfServiceLevel.AtLeastOnce, retain, ct);

    // Beim geordneten Beenden gibt es keinen Last Will, deshalb selbst abmelden.
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (!IsConnected)
            return;
        try
        {
            await SendAsync(StatusTopic, "offline", retain: true, cancellationToken);
            await _client.DisconnectAsync(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            // Die Verbindung ist genau jetzt abgerissen. Dann schreibt der Broker "offline" doch selbst (Last Will).
            _logger.LogInformation("Abmelden vom MQTT-Broker nicht nötig: {Reason}", ex.Message);
        }
    }

    public override void Dispose()
    {
        try
        {
            _client.Dispose();
        }
        catch (ObjectDisposedException)
        {
            // MQTTnet räumt gerade selbst auf, weil die Verbindung im selben Moment zuging. Geschlossen ist sie damit auch.
        }
        base.Dispose();
    }
}
