namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Eine Leitung zwischen Steuerung und Gerät. Bei Geräten mit mehreren Drähten (Schrittmotor, Waage) ist jeder eine eigene.
public enum Signal
{
    MotorStep,         // ein Impuls = ein kleiner Schritt
    MotorDirection,
    MotorEnable,       // Motor bestromt
    MotorSpeed,        // Drehzahl (PWM)
    Pusher,            // schiebt den Topf vom Band auf die Station und zurück, oder Topf und Dose aus dem Schrank
    Brake,             // hält den Aufzug fest. Strom an = offen, damit er ohne Strom nicht fällt
    LoadSensor,        // Lichtschranke: Es steht etwas in der Kabine
    Tipper,            // kippt die Dose aus
    HomeSwitch,        // Schalter am Nullpunkt (Shuttle links, Kabine unten). Danach zählt der ESP32 nur noch Schritte
    HeightStep,        // zweiter Motor des Shuttles: hoch und runter
    HeightDirection,
    HeightHomeSwitch,
    DepthStep,         // dritter Motor des Greifers: vor und zurück
    DepthDirection,
    DepthHomeSwitch,
    Claw,              // Greifer zu
    Tilt,              // Servo, der die Dose kippt
    Fork,              // Gabel des Shuttles: zieht ein Fach heraus und schiebt es zurück
    EndStop,           // Schalter: Topf steht an der Station
    OutletDrive,       // öffnet an der Luke den Auslass eines Behälters, damit die Zutat in die Dose läuft
    ScaleClock,        // Waage mit HX711 braucht zwei Leitungen
    ScaleData,
    Valve,
    FlowMeter,         // Impulse: je mehr Wasser, desto schneller
    PressureSensor,
    Pump,              // Auslauf: Schlauchpumpe der ersten Flasche
    SecondPump,
    Arm,               // Servo, der Karussell oder Auslauf über den Topf schwenkt
    Heater,
    TemperatureSensor,
    FreezerSensor,
    Door,              // Klappe der Spülmaschine
    Program,           // startet das Spülprogramm, statt dass jemand auf den Knopf drückt
    ProgramRunning     // Spülmaschine läuft noch
}

public enum PinMode { Input, Output, Analog }

// Welches Gerät welche Leitungen braucht. Neues Gerät = eine Zeile in SignalsOf.
public static class Wiring
{
    private static readonly Signal[] Shuttle =
    [
        Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch,
        Signal.HeightStep, Signal.HeightDirection, Signal.HeightHomeSwitch, Signal.Fork, Signal.Pusher
    ];

    private static readonly Signal[] Storage = [.. Shuttle, Signal.OutletDrive, Signal.ScaleClock, Signal.ScaleData];

    public static IReadOnlyList<Signal> SignalsOf(StationKind kind) => kind switch
    {
        StationKind.Transporter =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Pusher, Signal.Tipper, Signal.EndStop],
        StationKind.Gripper =>
        [
            Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch,
            Signal.HeightStep, Signal.HeightDirection, Signal.HeightHomeSwitch, Signal.DepthStep, Signal.DepthDirection, Signal.DepthHomeSwitch,
            Signal.Claw, Signal.Tilt, Signal.ScaleClock, Signal.ScaleData
        ],
        StationKind.Lift =>
        [
            Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Brake, Signal.Pusher,
            Signal.LoadSensor, Signal.HomeSwitch
        ],
        StationKind.PotStorage => Shuttle,
        StationKind.Dishwasher =>
        [
            Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch, Signal.Pusher,
            Signal.Door, Signal.Program, Signal.ProgramRunning
        ],
        StationKind.Doser => [Signal.MotorSpeed, Signal.ScaleClock, Signal.ScaleData],
        StationKind.Water => [Signal.Valve, Signal.FlowMeter, Signal.PressureSensor],
        StationKind.SpiceRack =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch, Signal.MotorSpeed, Signal.Arm],
        StationKind.Spout => [Signal.Valve, Signal.FlowMeter, Signal.PressureSensor, Signal.Pump, Signal.SecondPump, Signal.Arm],
        StationKind.Hob => [Signal.Heater, Signal.TemperatureSensor],
        StationKind.Mixer => [Signal.MotorSpeed],
        StationKind.Cupboard => Storage,
        StationKind.Fridge => [.. Storage, Signal.TemperatureSensor],
        StationKind.Freezer => [.. Storage, Signal.FreezerSensor],
        StationKind.FridgeFreezer => [.. Storage, Signal.TemperatureSensor, Signal.FreezerSensor],
        _ => []
    };

    public static PinMode ModeOf(Signal signal) => signal switch
    {
        Signal.HomeSwitch or Signal.HeightHomeSwitch or Signal.DepthHomeSwitch or Signal.ProgramRunning or Signal.LoadSensor or Signal.EndStop or Signal.ScaleData or Signal.FlowMeter => PinMode.Input,
        Signal.PressureSensor or Signal.TemperatureSensor or Signal.FreezerSensor => PinMode.Analog,
        _ => PinMode.Output
    };
}
