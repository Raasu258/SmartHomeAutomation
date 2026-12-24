namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Was in der Küche steht. Geräte (IsDevice) führen Befehle aus, der Rest ist nur Teil des 3D-Modells.
public enum StationKind
{
    Doser,         // gibt eine Zutat aus seinem Behälter in den Topf
    Water,         // dasselbe mit Wasser aus der Leitung: wird nie leer, hat dafür Ventil und Durchflussmesser
    Hob,           // erhitzt den Topf und hält die Temperatur
    Mixer,         // rührt
    Transporter,   // bewegt den Topf zwischen den Stationen

    Serving,       // Ausgabe: hier landet der fertige Topf
    Counter,
    Cupboard,
    Fridge,
    Sink,
    Wall
}

public static class StationKinds
{
    // Hat eine Steuerung, bekommt Befehle und meldet ihren Zustand.
    public static bool IsDevice(this StationKind kind) =>
        kind.Doses() || kind is StationKind.Hob or StationKind.Mixer or StationKind.Transporter;

    // Gibt genau ein bestimmtes Produkt in den Topf.
    public static bool Doses(this StationKind kind) => kind is StationKind.Doser or StationKind.Water;
}
