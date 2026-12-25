namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Was in der Küche steht. Geräte (IsDevice) führen Befehle aus, der Rest ist nur Teil des 3D-Modells.
public enum StationKind
{
    Doser,         // gibt eine Zutat aus seinem Behälter in den Topf
    Water,         // dasselbe mit Wasser aus der Leitung: wird nie leer, hat dafür Ventil und Durchflussmesser
    SpiceRack,     // Gewürzkarussell neben dem Herd: viele Gewürze, der Topf bleibt auf dem Herd stehen (HasArm)
    Spout,         // Auslauf am Herd: Wasser aus der Leitung und zwei Flaschen, ebenfalls ohne den Topf zu bewegen
    Drain,         // Abgießer neben dem Herd: senkt ein Sieb in den Topf und pumpt das Wasser in den Abfluss (DrainArm)
    Hob,           // erhitzt den Topf und hält die Temperatur
    Mixer,         // rührt
    Gripper,       // Greifer an einer Schiene über Band und Herden: kippt Dosen langsam in den Topf (GripperRail)
    Transporter,   // Band: bringt den Topf zu den Stationen und Dosen mit Zutaten zum Topf

    Lift,          // Aufzug: überbrückt die Höhe zwischen Band und Schränken, die darüber oder darunter sind

    // Lager mit Ausgabe: füllen eine Menge in eine Dose und stellen sie aufs Band (IsStorage)
    Cupboard,      // Trockenes, Raumtemperatur
    Fridge,
    Freezer,
    FridgeFreezer, // beides in einem Gerät, zwei Fächer (StoredItem.IsFrozen)

    PotStorage,    // Topfschrank: leere Töpfe in großen Fächern
    Dishwasher,    // Spülmaschine: Der Korb steht oben neben dem Band und fährt zum Spülen hinunter

    Controller,    // Steuerung (ESP32): an ihren Pins hängen andere Geräte (Wiring)

    Serving,       // Ausgabe: hier landet der fertige Topf
    Counter,
    Sink,
    Wall
}

public static class StationKinds
{
    // Hat eine Steuerung, bekommt Befehle und meldet ihren Zustand.
    public static bool IsDevice(this StationKind kind) =>
        kind.Doses() || kind.HasArm() || kind.HandsOver() || kind is StationKind.Drain or StationKind.Hob or StationKind.Mixer or StationKind.Gripper or StationKind.Transporter or StationKind.Lift or StationKind.Controller;

    // Gibt ein bestimmtes, fest eingestelltes Produkt in den Topf (Station.ProductId).
    public static bool Doses(this StationKind kind) => kind is StationKind.Doser || kind.IsOnMains();

    // Hängt an der Wasserleitung: Hat Druck, Ventil und Durchflussmesser und kann lecken.
    public static bool IsOnMains(this StationKind kind) => kind is StationKind.Water or StationKind.Spout;

    // Kommt mit einem Arm zum Topf auf dem Herd, statt dass der Topf zu ihm fährt (SwingArm).
    public static bool HasArm(this StationKind kind) => kind is StationKind.SpiceRack or StationKind.Spout;

    // Enthält verschiedene Produkte (Station.Contents).
    public static bool HasContents(this StationKind kind) => kind.IsStorage() || kind.HasArm();

    // Schrank, der eine Menge in einer Dose herausgibt.
    public static bool IsStorage(this StationKind kind) =>
        kind is StationKind.Cupboard or StationKind.Fridge or StationKind.Freezer or StationKind.FridgeFreezer;

    // Stellt etwas aufs Band oder nimmt es herunter und muss dafür auf seiner Höhe sein oder einen Aufzug neben sich haben (BeltAccess).
    public static bool HandsOver(this StationKind kind) => kind.IsStorage() || kind is StationKind.PotStorage or StationKind.Dishwasher;

    // Bewegt den Topf oder Dosen. Sein Motor lässt sich einstellen (MotorDrive).
    public static bool HasDrive(this StationKind kind) => kind is StationKind.Transporter or StationKind.Lift;

    // Hierhin muss das Band kommen, mit dem Topf oder um eine Dose zu holen.
    public static bool NeedsBelt(this StationKind kind) =>
        kind == StationKind.Serving || kind.IsDevice() && !kind.HasArm() && kind is not (StationKind.Drain or StationKind.Gripper or StationKind.Transporter or StationKind.Controller);
}
