namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Ein einzelnes Bauteil ausprobieren. Seconds: so lange bleibt es ausgefahren oder läuft.
public sealed record TestStationRequest(Signal Part, int Seconds = StationTest.DefaultSeconds);

public static class StationTest
{
    public const int DefaultSeconds = 3;
    public const int MaxSeconds = 10;
}

// Sent, Received: die Nachrichten genau so, wie sie über MQTT gingen. Wer ein eigenes Gerät programmiert, sieht hier, was ankommt.
// Hat das Gerät gar nicht geantwortet, steht in Received, was die Api stattdessen annimmt.
public sealed record StationTestDto(bool Succeeded, string? Error, string Topic, string Sent, string Received);
