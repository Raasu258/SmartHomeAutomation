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
    HomeSwitch,        // Schalter am Nullpunkt (Fach 1 an der Luke, Kabine unten). Danach zählt der ESP32 nur noch Schritte
    FreezerMotorStep,  // zweite Schiene der Kombi. Richtung und Freigabe teilt sie sich mit der ersten
    EndStop,           // Schalter: Topf steht an der Station
    Gripper,           // füllt im Schrank die Dose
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
    private static readonly Signal[] Storage =
    [
        Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch,
        Signal.Gripper, Signal.ScaleClock, Signal.ScaleData, Signal.Pusher
    ];

    public static IReadOnlyList<Signal> SignalsOf(StationKind kind) => kind switch
    {
        StationKind.Transporter =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Pusher, Signal.Tipper, Signal.EndStop],
        StationKind.Lift =>
        [
            Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Brake, Signal.Pusher,
            Signal.LoadSensor, Signal.HomeSwitch
        ],
        StationKind.PotStorage =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch, Signal.Pusher],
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
        StationKind.FridgeFreezer => [.. Storage, Signal.FreezerMotorStep, Signal.TemperatureSensor, Signal.FreezerSensor],
        _ => []
    };

    public static PinMode ModeOf(Signal signal) => signal switch
    {
        Signal.HomeSwitch or Signal.ProgramRunning or Signal.LoadSensor or Signal.EndStop or Signal.ScaleData or Signal.FlowMeter => PinMode.Input,
        Signal.PressureSensor or Signal.TemperatureSensor or Signal.FreezerSensor => PinMode.Analog,
        _ => PinMode.Output
    };
}
