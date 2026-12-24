namespace SmartHomeAutomation.Simulator;

// Abschnitt "Mqtt", gleich benannt wie in der Api: Beide müssen denselben Broker benutzen.
internal sealed class SimulatorSettings
{
    public string Host { get; init; } = "localhost";
    public int Port { get; init; } = 1883;
    public string? Username { get; init; }
    public string? Password { get; init; }
}
