using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Alle virtuellen Geräte, dazu Töpfe und Dosen, die unterwegs sind. Weiß nichts von MQTT und hat keine eigene Uhr: Zeit vergeht nur durch Advance.
// Dadurch ist das Verhalten immer gleich, und ein Test kann zehn Minuten Kochen in einer Millisekunde nachspielen.
internal sealed class SimulatedKitchen
{
    // Feiner rechnen als der Takt: Bei 60-fachem Zeitraffer wären es sonst sechs Sekunden am Stück und der Topf überhitzt.
    private static readonly TimeSpan MaxStep = TimeSpan.FromSeconds(0.5);

    private readonly Dictionary<Guid, VirtualStation> _stations = [];
    private readonly Queue<(Guid StationId, StationResult Result)> _results = new();
    private IReadOnlyList<LayoutStation> _layout = [];

    private readonly List<Cargo> _cargo = [];        // alle Töpfe und Dosen, die gerade nicht im Schrank sind
    private readonly Pot _potWithoutBelt = new();    // siehe PotAt

    public IEnumerable<Pot> Pots => _cargo.OfType<Pot>();
    public IEnumerable<Box> Boxes => _cargo.OfType<Box>();

    // Der Topf, der auf dieser Station steht. Ohne Band fährt ihn ein Mensch oder ein echtes Gerät. Dann weiß der Simulator
    // nicht, wo er ist, und glaubt der Steuerung, dass er da ist.
    public Pot? PotAt(Guid stationId) =>
        _stations.Values.Any(s => s is VirtualTransporter) ? Pots.FirstOrDefault(p => p.At == stationId) : _potWithoutBelt;

    public LayoutStation? Belt => _layout.FirstOrDefault(s => s.Kind == StationKind.Transporter);
    public Placement? BeltPlacement => Belt?.Placement;

    // Was bei diesem Gerät steht und weiter soll. Töpfe auf dem Herd gehören dem Band auch, stehen aber fest.
    public Cargo? CargoAt(Guid stationId) => _cargo.FirstOrDefault(c => c.HolderId == stationId && c.IsLoose);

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
        return CargoAt(belt.Id) is { } cargo && IsThere(cargo.Position) ? cargo : null;

        // Vielleicht ist es schon halb vom Band geschoben. Entscheidend ist, von welcher Stelle.
        bool IsThere(Point position)
        {
            var (x, z) = BeltTrack.Of(belt.Placement).ClosestTo(position.X, position.Z);
            return new Point(x, place.Y, z).DistanceTo(place) < 0.001;
        }
    }

    // Ein Schrank ist fertig: Steht er am Band, schiebt er es gleich darauf. Sonst wartet es an der Luke auf den Aufzug.
    public void HandOver(Cargo cargo, LayoutStation from)
    {
        if (FindLift(from) is null && Belt is { } belt)
            Put(cargo, belt.Id, HandoverPoint(belt, from));
        else
            Put(cargo, from.Id, ExitOf(from));
    }

    // Wohin die Rollen an der Luke etwas hinausfahren: aufs Band. null = der Aufzug holt es ab.
    public Point? CargoLeavesTo(LayoutStation storage) => FindLift(storage) is null && Belt is { } belt ? HandoverPoint(belt, storage) : null;

    // Die Luke eines Schranks: innen, so nah wie möglich am Aufzug oder am Band.
    public Point ExitOf(LayoutStation storage) => (FindLift(storage) ?? Belt) is { } neighbour
        ? HandoverPoint(storage, neighbour)
        : new Point(storage.Placement.X, storage.Placement.Y, storage.Placement.Z);

    private LayoutStation? FindLift(LayoutStation station) => FindAccess(station)?.LiftId is { } id ? FindInLayout(id) : null;

    // Wo etwas hingestellt wird, war in echt Platz. Stand hier noch etwas, hat es inzwischen jemand weggeräumt.
    public void Put(Cargo cargo, Guid holderId, Point position)
    {
        _cargo.RemoveAll(c => c.HolderId == holderId && c.IsLoose && c != cargo);
        (cargo.HolderId, cargo.Position) = (holderId, position);
        if (!_cargo.Contains(cargo))
            _cargo.Add(cargo);
    }

    // Der Topf ist auf seiner Station angekommen.
    public void Place(Pot pot, Guid stationId)
    {
        _cargo.RemoveAll(c => c is Pot other && other.At == stationId);
        pot.At = stationId;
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

        var (targetX, targetZ) = neighbour.Kind == StationKind.Transporter ? BeltTrack.Of(target).ClosestTo(place.X, place.Z) : (target.X, target.Z);
        var (along, side) = Footprint.ToLocal(targetX, targetZ, place);
        // Schränke: im Gang vor den Fächern, direkt hinter der Öffnung. Alles andere: so nah am Nachbarn wie möglich.
        var shelf = ShelfGrid.Of(station.Kind, place.Width, place.Height);
        var wall = shelf is null ? 0.08 : shelf.CellWidth / 2 + 0.02;
        var (maxAlong, maxSide) = (Math.Max(0, place.Width / 2 - wall), Math.Max(0, place.Depth / 2 - wall));
        var hatch = Footprint.ToRoom(
            Math.Clamp(along, -maxAlong, maxAlong), shelf?.SideOf(0, place.Depth) ?? Math.Clamp(side, -maxSide, maxSide), place);
        return new Point(hatch.X, BeltAccess.HatchHeight(place, belt), hatch.Z);
    }

    // Ist die Öffnung dieses Schranks frei? Stationen ohne Klappe sind immer offen.
    public bool IsOpen(Guid stationId) => !_stations.TryGetValue(stationId, out var station) || station is not VirtualShelf { IsOpen: false };

    // Steht draußen genau vor dieser Öffnung etwas, auf dem Band oder in der Kabine? Das merkt in echt eine Lichtschranke.
    public bool IsSomethingInFrontOf(LayoutStation storage)
    {
        if (FindLift(storage) is { } lift)
            return CargoAt(lift.Id) is { } inside && Math.Abs(inside.Position.Y - ExitOf(storage).Y) < 0.01;
        return CargoAt(storage.Id) is null && WaitingFor(storage) is not null;
    }

    // Im Schrank oder im Korb. Ab da merkt sich nur noch die Steuerung, wo es steht.
    public void PutAway(Cargo cargo) => _cargo.Remove(cargo);

    // Wohin ein Arm beim Testen zeigt: zum nächsten Herd. Ohne Herd zur Seite.
    public (double Angle, double Distance) TestDirection(Placement arm) =>
        _layout.Where(s => s.Kind == StationKind.Hob).MinBy(s => SwingArm.DistanceTo(s.Placement, arm)) is { } hob
            ? (SwingArm.AngleTo(hob.Placement, arm), Math.Min(SwingArm.DistanceTo(hob.Placement, arm), DrainArm.MaxReach))
            : (90, SwingArm.Reach);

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

            // Einen Topf auf einem arbeitenden Herd rechnet der Herd weiter. Alle anderen kühlen ab.
            var heated = _stations.Values.OfType<VirtualHob>().Where(h => h.IsWorking).Select(h => PotAt(h.Layout.Id)).ToList();
            foreach (var pot in Pots.Append(_potWithoutBelt).Except(heated))
                pot!.Advance(watt: 0, step.TotalSeconds);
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
        StationKind.Drain => new VirtualDrain(layout, this),
        StationKind.Hob => new VirtualHob(layout, this),
        StationKind.Mixer => new VirtualMixer(layout, this),
        StationKind.Gripper => new VirtualGripper(layout, this),
        StationKind.Transporter => new VirtualTransporter(layout, this),
        StationKind.Lift => new VirtualLift(layout, this),
        StationKind.PotStorage => new VirtualPotStorage(layout, this),
        StationKind.Dishwasher => new VirtualDishwasher(layout, this),
        StationKind.Controller => new VirtualController(layout, this),
        StationKind.Cupboard or StationKind.Fridge or StationKind.Freezer or StationKind.FridgeFreezer => new VirtualStorage(layout, this),
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout.Kind, "Kein Gerät.")
    };
}
