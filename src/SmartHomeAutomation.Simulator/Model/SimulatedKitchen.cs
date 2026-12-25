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

    public Pot Pot { get; private set; } = new();   // der, mit dem gerade gekocht wird

    // Wo der Topf steht. null = unterwegs oder noch keiner geholt.
    public Guid? PotAt { get; set; }

    // Die Dose, die gerade unterwegs ist.
    public Box? Box { get; set; }

    private LayoutStation? Belt => _layout.FirstOrDefault(s => s.Kind == StationKind.Transporter);
    public Placement? BeltPlacement => Belt?.Placement;

    // Was gerade bei diesem Gerät steht. Hat das Band beides, dann die Dose: Der Topf bleibt an seiner Station.
    public Cargo? CargoAt(Guid stationId) => Box?.HolderId == stationId ? Box : Pot.HolderId == stationId ? Pot : null;

    public BeltAccess? FindAccess(LayoutStation station) => BeltPlacement is not { } belt ? null
        : BeltAccess.Find(station.Kind, station.Placement, belt, _layout.Where(s => s.Kind == StationKind.Lift).Select(s => (s.Id, s.Placement)));

    // Was station hereinholen kann: Es steht schon an ihrer Luke oder auf dem Band genau davor.
    public Cargo? WaitingFor(LayoutStation station)
    {
        if (CargoAt(station.Id) is { } atHatch)
            return atHatch;
        if (Belt is not { } belt)
            return null;
        var place = HandoverPoint(belt, station);
        return IsThere(Box) ? Box : IsThere(Pot) && PotAt is null ? Pot : null;

        // Vielleicht ist es schon halb vom Band geschoben. Entscheidend ist, von welcher Stelle.
        bool IsThere(Cargo? cargo)
        {
            if (cargo?.HolderId != belt.Id)
                return false;
            var (x, z) = BeltTrack.Of(belt.Placement).ClosestTo(cargo.Position.X, cargo.Position.Z);
            return new Point(x, place.Y, z).DistanceTo(place) < 0.001;
        }
    }

    // Ein Schrank ist fertig: Steht er am Band, schiebt er es gleich darauf. Sonst wartet es an der Luke auf den Aufzug.
    public void HandOver(Cargo cargo, LayoutStation from)
    {
        if (FindAccess(from) is { LiftId: { } liftId } && FindInLayout(liftId) is { } lift)
            (cargo.HolderId, cargo.Position) = (from.Id, HandoverPoint(from, lift));
        else if (Belt is { } belt)
            (cargo.HolderId, cargo.Position) = (belt.Id, HandoverPoint(belt, from));
        else
            cargo.HolderId = from.Id;
    }

    // Wo station etwas an neighbour übergibt oder von dort bekommt. Nur mit einem Band im Bauplan.
    public Point HandoverPoint(LayoutStation station, LayoutStation neighbour)
    {
        var (belt, place, target) = (BeltPlacement!, station.Placement, neighbour.Placement);
        if (station.Kind == StationKind.Transporter)
        {
            var (x, z) = BeltTrack.Of(place).ClosestTo(target.X, target.Z);
            return new Point(x, BeltAccess.SurfaceOf(place), z);
        }

        const double wall = 0.08;   // Luke: innen im Schrank, so nah am Nachbarn wie möglich
        var (along, side) = Footprint.ToLocal(target.X, target.Z, place);
        var (maxAlong, maxSide) = (Math.Max(0, place.Width / 2 - wall), Math.Max(0, place.Depth / 2 - wall));
        var hatch = Footprint.ToRoom(Math.Clamp(along, -maxAlong, maxAlong), Math.Clamp(side, -maxSide, maxSide), place);
        return new Point(hatch.X, BeltAccess.HatchHeight(place, belt), hatch.Z);
    }

    // Fährt ein Mensch oder ein echtes Gerät den Topf, weiß der Simulator nicht, wo er ist, und glaubt der Steuerung.
    public bool KnowsPotPosition => _stations.Values.Any(s => s is VirtualTransporter);

    // Der alte Topf und eine liegen gebliebene Dose sind damit weg, wie wenn jemand die Küche aufgeräumt hätte.
    public void TakeNewPot() => (Pot, PotAt, Box) = (new Pot(), null, null);

    // Im Schrank oder im Korb. Ab da merkt sich nur noch die Steuerung, wo er steht.
    public void PutAway(Cargo cargo)
    {
        if (cargo == Box)
            Box = null;
        else
            (Pot, PotAt) = (new Pot(), null);
    }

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
        StationKind.SpiceRack => new VirtualSpiceRack(layout, this),
        StationKind.Spout => new VirtualSpout(layout, this),
        StationKind.Hob => new VirtualHob(layout, this),
        StationKind.Mixer => new VirtualMixer(layout, this),
        StationKind.Transporter => new VirtualTransporter(layout, this),
        StationKind.Lift => new VirtualLift(layout, this),
        StationKind.PotStorage => new VirtualPotStorage(layout, this),
        StationKind.Dishwasher => new VirtualDishwasher(layout, this),
        StationKind.Controller => new VirtualController(layout, this),
        StationKind.Cupboard or StationKind.Fridge or StationKind.Freezer or StationKind.FridgeFreezer => new VirtualStorage(layout, this),
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout.Kind, "Kein Gerät.")
    };
}
