using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Alle virtuellen Geräte und der eine Topf. Weiß nichts von MQTT und hat keine eigene Uhr: Zeit vergeht nur durch Advance.
// Dadurch ist das Verhalten immer gleich, und ein Test kann zehn Minuten Kochen in einer Millisekunde nachspielen.
internal sealed class SimulatedKitchen
{
    // Feiner rechnen als der Takt: Bei 60-fachem Zeitraffer wären es sonst sechs Sekunden am Stück und der Topf überhitzt.
    private static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(0.5);

    private readonly Dictionary<Guid, VirtualStation> _stations = [];
    private readonly Queue<(Guid StationId, StationResult Result)> _results = new();
    private IReadOnlyList<LayoutStation> _layout = [];

    public Pot Pot { get; private set; } = new();

    // Wo der Topf steht. null = unterwegs oder noch keiner geholt.
    public Guid? PotAt { get; set; }

    // Die Dose, die gerade auf dem Band steht.
    public Box? Box { get; set; }

    public BeltTrack? Belt => _layout.FirstOrDefault(s => s.Kind == StationKind.Transporter) is { } belt
        ? new BeltTrack(belt.X, belt.Z, belt.Width, belt.Rotation)
        : null;

    // Fährt ein Mensch oder ein echtes Gerät den Topf, weiß der Simulator nicht, wo er ist, und glaubt der Steuerung.
    public bool KnowsPotPosition => _stations.Values.Any(s => s is VirtualTransporter);

    public void TakeNewPot() => Pot = new Pot();
    public LayoutStation? FindInLayout(Guid id) => _layout.FirstOrDefault(s => s.Id == id);

    // Kommt alle paar Sekunden, meist unverändert. Vorhandene Geräte behalten deshalb ihren Zustand (Füllstand, Arbeit).
    public void Apply(KitchenLayout layout)
    {
        _layout = layout.Stations;
        var simulated = layout.Stations.Where(s => s.IsSimulated && s.Kind.IsDevice()).ToDictionary(s => s.Id);

        foreach (var id in _stations.Keys.Except(simulated.Keys).ToList())
            _stations.Remove(id);

        foreach (var (id, station) in simulated)
        {
            if (_stations.TryGetValue(id, out var existing))
                existing.Layout = station;
            else
                _stations[id] = Create(station);
        }
    }

    // Für unbekannte Ids passiert nichts: Der Befehl ist für ein echtes Gerät.
    public void Receive(Guid stationId, StationCommand command)
    {
        if (_stations.TryGetValue(stationId, out var station) && IsPowered(station))
            station.Receive(command);
    }

    public void StopAll()
    {
        foreach (var station in _stations.Values)
            station.Receive(StationCommand.New(StationAction.Stop));
    }

    public void Advance(TimeSpan time)
    {
        while (time > TimeSpan.Zero)
        {
            var step = time < MaxStep ? time : MaxStep;
            foreach (var station in _stations.Values)
            {
                if (IsPowered(station))
                    station.Advance(step);
                else
                    station.PowerOff();
            }

            // Heizt gerade ein Herd, rechnet er den Topf selbst weiter. Sonst kühlt er ab.
            if (!_stations.Values.Any(s => s is VirtualHob { IsWorking: true }))
                Pot.Advance(watt: 0, step.TotalSeconds);
            time -= step;
        }
    }

    public IReadOnlyDictionary<Guid, StationState> GetStates() =>
        _stations.Where(s => IsPowered(s.Value)).ToDictionary(s => s.Key, s => s.Value.GetState());

    // Ein Gerät ohne Steuerung hat seine eigene. An einer kaputten hört es keine Befehle und meldet nichts.
    private bool IsPowered(VirtualStation station) => station.Layout.ControllerId is not { } id
        || _stations.TryGetValue(id, out var controller) && !controller.IsBroken;

    // Holt die Ergebnisse ab, die seit dem letzten Mal fertig geworden sind.
    public IReadOnlyList<(Guid StationId, StationResult Result)> TakeResults()
    {
        var results = _results.ToList();
        _results.Clear();
        return results;
    }

    internal void Report(Guid stationId, StationResult result) => _results.Enqueue((stationId, result));

    private VirtualStation Create(LayoutStation layout) => layout.Kind switch
    {
        StationKind.Doser => new VirtualDoser(layout, this),
        StationKind.Water => new VirtualWater(layout, this),
        StationKind.Hob => new VirtualHob(layout, this),
        StationKind.Mixer => new VirtualMixer(layout, this),
        StationKind.Transporter => new VirtualTransporter(layout, this),
        StationKind.Controller => new VirtualController(layout, this),
        StationKind.Cupboard or StationKind.Fridge or StationKind.Freezer or StationKind.FridgeFreezer => new VirtualStorage(layout, this),
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout.Kind, "Kein Gerät.")
    };
}
