using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Draht zu den Stationen. Kitchen weiß nicht, dass dahinter MQTT steckt (Api/Kitchen/MqttStationGateway.cs), und auch nicht,
// ob eine Station echt oder simuliert ist.
public interface IStationGateway
{
    bool IsConnected { get; }

    // Letzte Meldung der Station. null = meldet sich nicht (mehr).
    StationState? GetState(Guid stationId);

    // Schickt einen Arbeitsbefehl und wartet auf sein Ergebnis. Verstummt die Station vorher, ist auch das ein Ergebnis
    // (Succeeded = false). Ohne Zeitlimit, das setzt der Aufrufer.
    Task<StationResult> ExecuteAsync(Guid stationId, StationCommand command, CancellationToken ct = default);

    // Für Stop, Refill, Reset, Break: schicken und nicht warten.
    Task SendAsync(Guid stationId, StationCommand command, CancellationToken ct = default);

    // Schaltet alles aus, was sich je gemeldet hat.
    Task StopAllAsync(CancellationToken ct = default);
}
