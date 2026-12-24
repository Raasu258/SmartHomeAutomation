namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Welche Pins eines ESP32 (WROOM, das übliche DevKit) wofür taugen. Nicht dabei, weil sie Ärger machen:
//   6–11         hängen am Flash-Speicher
//   0 2 5 12 15  entscheiden beim Einschalten, wie der Chip startet
//   1 3          USB-Anschluss zum Programmieren
public static class Esp32
{
    private static readonly int[] InputOnly = [34, 35, 36, 39];

    // Analog messen geht mit WLAN nur an ADC1, das sind 32 bis 39. Als Ausgang deshalb erst zum Schluss nehmen.
    private static readonly int[] AnalogOrOutput = [32, 33];
    private static readonly int[] Digital = [4, 13, 14, 16, 17, 18, 19, 21, 22, 23, 25, 26, 27];

    // Die besten zuerst.
    public static IReadOnlyList<int> PinsFor(PinMode mode) => mode switch
    {
        PinMode.Analog => [.. InputOnly, .. AnalogOrOutput],
        PinMode.Output => [.. Digital, .. AnalogOrOutput],
        _ => [.. InputOnly, .. Digital, .. AnalogOrOutput]
    };
}
