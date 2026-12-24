namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Eine angeschlossene Leitung. FreePins: wohin man sie an derselben Steuerung umstecken könnte.
public sealed record WireDto(Signal Signal, PinMode Mode, int Pin, IReadOnlyList<int> FreePins);

// null = abziehen
public sealed record ConnectStationRequest(Guid? ControllerId);

public sealed record ChangePinRequest(int Pin);
