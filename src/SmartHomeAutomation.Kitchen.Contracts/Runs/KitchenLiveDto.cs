using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// Alles, was das 3D-Modell braucht, in einer Antwort. IsConnected: Verbindung zum MQTT-Broker steht.
public sealed record KitchenLiveDto(bool IsConnected, int Speed, IReadOnlyList<LiveStationDto> Stations, IReadOnlyList<VesselDto> Vessels, RunDto? Run);

// State null = meldet sich nicht (oder ist ein Möbelstück, siehe IsDevice).
public sealed record LiveStationDto(StationDto Station, bool IsDevice, StationState? State);
