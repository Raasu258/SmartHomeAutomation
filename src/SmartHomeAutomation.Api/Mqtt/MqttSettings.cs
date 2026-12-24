namespace SmartHomeAutomation.Api.Mqtt;

// Abschnitt "Mqtt" der Konfiguration. Ohne Host ist alles, was MQTT braucht, abgeschaltet.
internal sealed class MqttSettings
{
    public string? Host { get; init; }
    public int Port { get; init; } = 1883;
    public string? Username { get; init; }
    public string? Password { get; init; }

    public bool IsEnabled => !string.IsNullOrWhiteSpace(Host);
}
