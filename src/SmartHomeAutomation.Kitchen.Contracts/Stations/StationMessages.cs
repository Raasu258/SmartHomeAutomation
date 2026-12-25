using System.Text.Json;
using System.Text.Json.Serialization;
using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Die Sprache zwischen Steuerung (Api) und Stationen, als JSON über MQTT. Simulator und echte Geräte (ESP32) sprechen
// dieselbe, deshalb merkt die Steuerung keinen Unterschied. Beschreibung mit Beispielen: src/docu/simulated-kitchen.md
public static class StationTopics
{
    private const string Root = "smarthome/kitchen";

    public const string Layout = $"{Root}/layout";          // Api → alle, retained
    public const string AnyCommand = $"{Root}/+/command";
    public const string AnyState = $"{Root}/+/state";
    public const string AnyResult = $"{Root}/+/result";

    // "online" / "offline" der Api. Bei "offline" muss jede Station von selbst ausschalten.
    public const string ControllerStatus = "smarthome/status";

    public static string Command(Guid stationId) => $"{Root}/{stationId}/command";   // Api → Station
    public static string State(Guid stationId) => $"{Root}/{stationId}/state";       // Station → Api, mindestens alle 2 s
    public static string Result(Guid stationId) => $"{Root}/{stationId}/result";     // Station → Api, einmal pro Befehl

    // "smarthome/kitchen/<id>/state" → id
    public static Guid? StationIdOf(string topic) =>
        topic.Split('/') is [_, _, var id, _] && Guid.TryParse(id, out var stationId) ? stationId : null;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

public enum StationAction
{
    // Arbeit. Dauert, endet mit genau einem StationResult.
    Dose,       // Amount in der Einheit der Station. Mit Arm (Gewürzkarussell, Auslauf): in den Topf bei TargetStationId, und zwar
                // Amount (in Unit) von ProductId auf Platz Slot. Ohne Slot gibt der Auslauf Wasser
    Heat,       // auf TargetTemperature bringen, dann Seconds lang halten, dann ausschalten
    Mix,        // Seconds lang rühren
    TakePot,    // Topfschrank, Spülmaschine: Topf vom Platz Slot herausgeben. Band (ohne Topfschrank): er steht am Anfang bereit
    TakeBox,    // Spülmaschine: Dose vom Platz Slot herausgeben
    MovePot,    // Band: Topf von FromStationId zu TargetStationId bringen. Ohne FromStationId wartet er schon auf dem Band.
                // IsEmpty: Jemand hat ihn gerade geleert, er steht leer bei FromStationId
    MoveBox,    // Band: Dose oder Behälter zu TargetStationId bringen
    Fetch,      // Schrank: Amount (in Unit) von ProductId in eine Dose füllen und herausgeben. BoxSlot: Fach der Dose, Slot: Fach der Zutat, IsFrozen: aus dem Gefrierfach
    TakeContainer, // Schrank: den ganzen Behälter aus Fach Slot herausgeben. Amount (in Unit): so viel von ProductId ist darin
    EmptyBox,   // Greifer: Was vor TargetStationId auf dem Band steht, in den Topf dort kippen und zurückstellen. Mit Amount (in Unit) nur so viel
                // Band, wenn es keinen Greifer gibt: die Dose in den Topf bei TargetStationId kippen, dann leer zu FromStationId (Schrank, Aufzug oder Spülmaschine) bringen
    Drain,      // Abgießer: Wasser aus dem Topf bei TargetStationId pumpen, bis das Sieb Luft zieht. Amount (in Unit): so viel wird es ungefähr
    Carry,      // Aufzug: was bei FromStationId bereitsteht, zu TargetStationId bringen. Eins davon ist das Band
    Store,      // Schränke, Spülmaschine: hereinholen, was vor der Luke steht, und auf Platz Slot stellen. IsFrozen: ins Gefrierfach
    Wash,       // Spülmaschine: Korb hinunter, Seconds lang spülen, Korb hinauf, trocknen
    Test,       // nur das Bauteil Part bewegen, Seconds lang so lassen, zurück in die Ruhestellung (Wiring.TestablePartsOf)

    // Wirkt sofort, ohne StationResult.
    Stop,       // sofort alles aus. Ein laufender Befehl endet mit Succeeded = false.
    Refill,     // Behälter wurde aufgefüllt
    Reset,      // Störung ist behoben
    Clear,      // Band: Jemand hat weggenommen, was bei FromStationId stand oder liegen geblieben war

    // Störungen auslösen, nur im Simulator. Reset behebt sie.
    Break,      // Gerät kaputt
    CutWater,   // Absperrhahn zu oder kein Druck in der Leitung
    Leak,       // Wasser läuft, obwohl das Ventil zu ist
    Clog        // Abgießer: Sieb verstopft
}

// Id: Der Broker darf eine Nachricht doppelt zustellen. Eine Station führt dieselbe Id nur einmal aus.
// Power: Heizleistung beim Herd, Drehzahl beim Rührer, in Prozent. Null = volle Leistung.
public sealed record StationCommand(
    Guid Id,
    StationAction Action,
    decimal? Amount = null,
    int? TargetTemperature = null,
    int? Seconds = null,
    Guid? TargetStationId = null,
    int? Power = null,
    Guid? FromStationId = null,
    Guid? ProductId = null,
    MeasuringUnit? Unit = null,
    bool? IsFrozen = null,
    int? Slot = null,
    int? BoxSlot = null,
    bool? IsEmpty = null,
    Signal? Part = null)
{
    public static StationCommand New(
        StationAction action, decimal? amount = null, int? targetTemperature = null, int? seconds = null,
        Guid? targetStationId = null, int? power = null, Guid? fromStationId = null, Guid? productId = null, MeasuringUnit? unit = null,
        bool? isFrozen = null, int? slot = null, int? boxSlot = null, bool? isEmpty = null, Signal? part = null) =>
        new(Guid.CreateVersion7(), action, amount, targetTemperature, seconds, targetStationId, power, fromStationId, productId, unit, isFrozen, slot,
            boxSlot, isEmpty, part);
}

// Dosed: Wie viel beim Dosieren wirklich im Topf gelandet ist, auch wenn es schiefging. Nur dann darf man wiederholen.
public sealed record StationResult(Guid CommandId, bool Succeeded, string? Error = null, decimal? Dosed = null);

// CommandId: woran die Station gerade arbeitet. Null = frei. Daran merkt die Steuerung, wenn ein Gerät neu gestartet ist
// und seinen Befehl vergessen hat.
// Temperature (Herd, Kühlschrank), Level (Dosierer: Füllstand), Pots und Box (wo Töpfe und Dose sind, meldet das Gerät, bei dem sie gerade sind.
// Töpfe auf Herd, Rührer und Ausgabe meldet das Band, es hat sie dorthin geschoben),
// Pressure (Wasser: bar vor dem Ventil), Flow (Wasser: Liter pro Minute, beim Abgießer hinaus).
// Height: Boden der Kabine (Aufzug) oder des Korbs (Spülmaschine) über dem Fußboden.
// Shuttle (Schränke): wo der Wagen vor den Fächern ist und was er trägt.
// Gripper: wo der Greifer ist (GripperRail). Bei der Spülmaschine: wo ihr Wendearm ist.
// Slider (Band): wo der Schieber ist (BeltSlider).
// Hatch (Schränke): wie weit die Klappe vor der Öffnung offen ist, 0 bis 1.
// Rollers (Aufzug, Schränke): Die Rollen in der Kabine oder an der Luke laufen und bewegen, was darauf steht. 1 = hinaus, -1 = herein.
// Rail (Gewürzkarussell): welcher Platz gerade vorne steht, siehe Carousel.
// Arm (Gewürzkarussell, Auslauf, Abgießer): wohin der Arm zeigt, in Grad (SwingArm).
// Spoon (Gewürzkarussell): was der Löffel gerade macht (Carousel).
// Strainer (Abgießer): wo das Sieb ist (DrainArm).
// Signals: was gerade auf den Leitungen zur Steuerung liegt. Nur zum Nachsehen, die Steuerung (Api) rechnet nicht damit.
public sealed record StationState(
    Guid? CommandId = null,
    string? Error = null,
    double? Temperature = null,
    double? FreezerTemperature = null,
    decimal? Level = null,
    IReadOnlyList<PotState>? Pots = null,
    double? Pressure = null,
    double? Flow = null,
    BoxState? Box = null,
    MotorState? Motor = null,
    IReadOnlyDictionary<Signal, double>? Signals = null,
    double? Rail = null,
    ShuttleState? Shuttle = null,
    GripperState? Gripper = null,
    SliderState? Slider = null,
    int? Rollers = null,
    double? Hatch = null,
    double? Height = null,
    double? Arm = null,
    StrainerState? Strainer = null,
    SpoonState? Spoon = null);

// Along, Height, Reach: siehe ShelfGrid.
// Container: Der Behälter aus diesem Fach (IsFrozen: im Gefrierteil) ist gerade auf der Gabel.
// Taken: Topf, Dose oder Behälter aus diesem Fach (TakenIsFrozen: im Gefrierteil) sind schon unterwegs, wo genau steht in Pots und
// Box. Im Schrank steht dort nichts mehr.
public sealed record ShuttleState(double Along, double Height, double Reach, int? Container, bool IsFrozen, int? Taken, bool TakenIsFrozen, bool IsPouring);

public sealed record GripperState(double Along, double Side, double Height, bool IsClosed, bool IsPouring);

// Tilt: 0 = aufrecht, 180 = umgedreht, in Grad.
public sealed record SpoonState(double Tilt, double Grams, bool IsFilling, bool IsPouring);

// Reach: wie weit der Arm ausgefahren ist, Height: Unterkante des Siebs über dem Fuß der Station.
public sealed record StrainerState(double Reach, double Height, bool IsPumping, bool IsRinsing);

// At: die Station, auf der er steht. null = unterwegs oder an einer Luke.
// Tilt: so weit hat ihn der Wendearm der Spülmaschine gedreht, in Grad.
// Filled, Water: wie hoch der Inhalt steht und wie viel davon klares Wasser ist, in Metern. Nur fürs Bild, ein echtes Band weiß das nicht.
public sealed record PotState(double X, double Y, double Z, Guid? At, double Tilt = 0, double Filled = 0, double Water = 0);

// Along: wo er am Band steht, Reach: wie weit sein Arm ausgefahren ist, Side: auf welcher Seite er fährt (1 = vorne).
public sealed record SliderState(double Along, double Reach, int Side, bool IsHolding);

// IsLiquid: nur fürs Bild, ob es fließt oder rieselt.
// ProductId: Es ist keine Dose, sondern der Behälter mit dieser Zutat. Tilt: so schräg hält ihn der Greifer, in Grad. IsTipping: Das
// Band kippt die Dose aus, weil es keinen Greifer gibt.
public sealed record BoxState(double X, double Y, double Z, bool IsFull, bool IsTipping, double Tilt = 0, Guid? ProductId = null, bool IsLiquid = false);

// Antrieb von Band oder Aufzug. Speed in m/s, Effort: wie viel Prozent seiner Kraft der Motor gerade braucht.
public sealed record MotorState(double Speed, double LoadKg, double Effort);

// Aus Placement und Drive rechnen die Geräte ihre Wege und wie schnell es geht (BeltTrack, BeltAccess, MotorDrive, ShelfGrid).
// ControllerId und Pins: an welcher Steuerung das Gerät hängt. Ein ESP32 sucht sich hier heraus, was an ihm angeschlossen ist.
// Speed: Zeitraffer für den Simulator. Mit echten Geräten immer 1.
public sealed record KitchenLayout(int Speed, IReadOnlyList<LayoutStation> Stations);

public sealed record LayoutStation(
    Guid Id, string Name, StationKind Kind, bool IsSimulated, Placement Placement,
    MeasuringUnit? Unit, decimal? Capacity, MotorDrive? Drive = null,
    Guid? ControllerId = null, IReadOnlyDictionary<Signal, int>? Pins = null);
