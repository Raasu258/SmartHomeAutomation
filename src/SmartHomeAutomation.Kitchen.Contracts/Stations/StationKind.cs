namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Was in der Küche steht. Die ersten vier sind Geräte und führen Befehle aus, der Rest ist nur Teil des 3D-Modells.
public enum StationKind
{
    Doser,         // gibt eine Zutat in den Topf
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
        kind is StationKind.Doser or StationKind.Hob or StationKind.Mixer or StationKind.Transporter;
}
