using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Wenn MQTT ausgeschaltet ist. Bauplan und 3D-Modell funktionieren trotzdem, nur gekocht wird dann von Hand.
internal sealed class NoStationGateway : IStationGateway
{
    public bool IsConnected => false;
    public StationState? GetState(Guid stationId) => null;

    public Task<StationResult> ExecuteAsync(Guid stationId, StationCommand command, CancellationToken ct = default) =>
        Task.FromResult(new StationResult(command.Id, false, Mark("Keine Verbindung zu den Stationen.")));

    public Task SendAsync(Guid stationId, StationCommand command, CancellationToken ct = default) => Task.CompletedTask;
    public Task StopAllAsync(CancellationToken ct = default) => Task.CompletedTask;
}
