namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Eine Leitung zwischen Steuerung und Gerät. Bei Geräten mit mehreren Drähten (Schrittmotor, Waage) ist jeder eine eigene.
public enum Signal
{
    MotorStep,         // ein Impuls = ein kleiner Schritt
    MotorDirection,
    MotorEnable,       // Motor bestromt
    MotorSpeed,        // Drehzahl (PWM)
    Pusher,            // Band: Arm des Schiebers. Aufzug und Schränke: Rollen, die etwas hinaus- oder hereinfahren
    SliderStep,        // Wagen des Schiebers, am Band entlang
    SliderDirection,
    SliderHomeSwitch,
    Magnet,            // hält den Topf am Arm fest
    Brake,             // hält den Aufzug fest. Strom an = offen, damit er ohne Strom nicht fällt
    LoadSensor,        // Lichtschranke: Es steht etwas in der Kabine
    Tipper,            // kippt die Dose aus
    HomeSwitch,        // Schalter am Nullpunkt (Shuttle links, Kabine unten). Danach zählt der ESP32 nur noch Schritte
    HeightStep,        // hoch und runter: Shuttle, Greifer, Sieb des Abgießers
    HeightDirection,
    HeightHomeSwitch,
    DepthStep,         // Greifer: vor und zurück. Abgießer: Arm aus- und einfahren
    DepthDirection,
    DepthHomeSwitch,
    Claw,              // Greifer oder Wendearm: Klaue zu
    Tilt,              // Servo, der Dose oder Löffel kippt, oder alles in der Spülmaschine auf den Kopf stellt
    Fork,              // Gabel des Shuttles: zieht ein Fach heraus und schiebt es zurück
    EndStop,           // Schalter: Topf steht an der Station
    OutletDrive,       // öffnet an der Luke den Auslass eines Behälters, damit die Zutat in die Dose läuft
    ScaleClock,        // Waage mit HX711 braucht zwei Leitungen
    ScaleData,
    Valve,             // Magnetventil: Wasser zum Kochen, beim Abgießer zum Spülen des Siebs
    FlowMeter,         // Impulse: je mehr Wasser, desto schneller
    PressureSensor,    // Wasserleitung. Beim Abgießer Unterdruck: 0 = zieht Luft, viel = verstopft
    Pump,              // Auslauf: Schlauchpumpe der ersten Flasche
    SecondPump,
    Arm,               // Servo, der Karussell, Auslauf oder Abgießer über den Topf schwenkt
    Heater,
    TemperatureSensor,
    FreezerSensor,
    Hatch,             // Klappe vor der Öffnung eines Schranks, fährt nach oben auf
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
        Signal.HeightStep, Signal.HeightDirection, Signal.HeightHomeSwitch, Signal.Fork, Signal.Pusher, Signal.Hatch
    ];

    private static readonly Signal[] Storage = [.. Shuttle, Signal.OutletDrive, Signal.ScaleClock, Signal.ScaleData];

    public static IReadOnlyList<Signal> SignalsOf(StationKind kind) => kind switch
    {
        StationKind.Transporter =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Tipper, Signal.EndStop,
             Signal.Pusher, Signal.SliderStep, Signal.SliderDirection, Signal.SliderHomeSwitch, Signal.Magnet],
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
            Signal.Door, Signal.Program, Signal.ProgramRunning, Signal.Claw, Signal.Tilt
        ],
        StationKind.Doser => [Signal.MotorSpeed, Signal.ScaleClock, Signal.ScaleData],
        StationKind.Water => [Signal.Valve, Signal.FlowMeter, Signal.PressureSensor],
        StationKind.SpiceRack =>
            [Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.HomeSwitch, Signal.MotorSpeed,
             Signal.Arm, Signal.Tilt, Signal.ScaleClock, Signal.ScaleData],
        StationKind.Spout => [Signal.Valve, Signal.FlowMeter, Signal.PressureSensor, Signal.Pump, Signal.SecondPump, Signal.Arm],
        // Vier Antriebe: schwenken (Servo), ausfahren, senken, pumpen. Der Drucksensor sitzt zwischen Sieb und Pumpe.
        StationKind.Drain =>
        [
            Signal.MotorStep, Signal.MotorDirection, Signal.MotorEnable, Signal.Arm,
            Signal.DepthStep, Signal.DepthDirection, Signal.DepthHomeSwitch, Signal.HeightStep, Signal.HeightDirection, Signal.HeightHomeSwitch,
            Signal.PressureSensor, Signal.Valve
        ],
        StationKind.Hob => [Signal.Heater, Signal.TemperatureSensor],
        StationKind.Mixer => [Signal.MotorSpeed],
        StationKind.Cupboard => Storage,
        StationKind.Fridge => [.. Storage, Signal.TemperatureSensor],
        StationKind.Freezer => [.. Storage, Signal.FreezerSensor],
        StationKind.FridgeFreezer => [.. Storage, Signal.TemperatureSensor, Signal.FreezerSensor],
        _ => []
    };

    // Was sich einzeln ausprobieren lässt, auch ohne Topf. Es fehlt alles, was heizt oder etwas ausschüttet: Das geht nur beim Kochen.
    public static IReadOnlyList<Signal> TestablePartsOf(StationKind kind) => kind switch
    {
        StationKind.Transporter => [Signal.MotorStep, Signal.SliderStep, Signal.Pusher, Signal.Magnet],
        StationKind.Gripper => [Signal.MotorStep, Signal.DepthStep, Signal.HeightStep, Signal.Claw],
        StationKind.Lift => [Signal.MotorStep, Signal.Pusher],
        StationKind.Dishwasher => [Signal.MotorStep],
        StationKind.SpiceRack => [Signal.MotorStep, Signal.Arm, Signal.Tilt],
        StationKind.Spout => [Signal.Arm],
        StationKind.Drain => [Signal.Arm, Signal.DepthStep, Signal.HeightStep, Signal.MotorStep, Signal.Valve],
        StationKind.Mixer => [Signal.MotorSpeed],
        _ when kind.IsStorage() || kind == StationKind.PotStorage => [Signal.MotorStep, Signal.HeightStep, Signal.Fork, Signal.Pusher, Signal.Hatch],
        _ => []
    };

    public static PinMode ModeOf(Signal signal) => signal switch
    {
        Signal.HomeSwitch or Signal.HeightHomeSwitch or Signal.DepthHomeSwitch or Signal.SliderHomeSwitch or Signal.ProgramRunning or Signal.LoadSensor or Signal.EndStop or Signal.ScaleData or Signal.FlowMeter => PinMode.Input,
        Signal.PressureSensor or Signal.TemperatureSensor or Signal.FreezerSensor => PinMode.Analog,
        _ => PinMode.Output
    };
}
