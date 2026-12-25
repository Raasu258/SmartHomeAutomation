using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Plant alles rund um Töpfe und Dosen: welche genommen werden, wohin sie danach kommen und wann gespült wird. Der
// RecipePlan kümmert sich nur ums Kochen und fragt hier nach.
//
//   Schrank → Topf → Spülkorb → (voll oder nichts Sauberes mehr da) spülen → zurück in ein freies Fach
//
// Rechnet mit, wo gerade was steht und wie schmutzig es ist. Jeder Schritt trägt den neuen Stand in PlannedStep.After, und
// der KitchenRunner speichert ihn, sobald der Schritt wirklich geschafft ist.
//
// Ohne Spülmaschine spült ein Mensch. add: hängt einen Schritt an die Checkliste. now: für die Frage, was zu lange stand.
internal sealed class DishPlan(IReadOnlyList<Station> stations, DateTime now, Action<PlannedStep> add)
{
    private readonly Dictionary<Guid, VesselState> _vessels = stations.SelectMany(s => s.Vessels).ToDictionary(v => v.Id, v => v.ToState());
    private readonly Station? _belt = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);
    private readonly Station? _dishwasher = stations.FirstOrDefault(s => s.Kind == StationKind.Dishwasher);
    private List<PlannedStep>? _ahead;   // siehe PlanAhead
    private readonly Dictionary<(Guid StationId, Guid ProductId), decimal> _taken = [];
    private readonly HashSet<Guid> _inUse = [];   // Töpfe, in denen gerade gekocht wird

    // Zu welchem Rezept und welchem Herd die nächsten Schritte gehören.
    public PlanSection Section { get; set; } = new();

    // ---- Topf ----

    // Besorgt einen Topf für ein Rezept. At: wo er schon steht, null = wartet auf dem Band. PotId null = hat keine Nummer.
    public (Guid? PotId, Guid? At) TakePot(IReadOnlyCollection<Guid> ingredients)
    {
        if (ClearTable(ingredients) is { } reusable)
        {
            _inUse.Add(reusable.Id);
            return (reusable.Id, reusable.StationId);
        }

        // Steht im Korb schon ein sauberer, wird es der, und damit ist auch wieder Platz. Sonst erst spülen, wenn er voll ist.
        var racked = InRack.Where(v => v.Kind == VesselKind.Pot).ToList();
        if (racked.Count > 0 && !racked.Any(v => v.IsClean) && (FindRackPlace(VesselKind.Box) is null || FindCleanPot() is null))
            Wash();
        if (FindCleanPot() is null && All(VesselKind.Pot).FirstOrDefault(v => v.Slot is not null) is { } dirty)
            WashByHand(dirty);
        if (FindCleanPot() is not { } pot)
        {
            // Kein Topfschrank, oder keiner darin: Jemand hat einen an den Anfang des Bands gestellt.
            Use(_belt!, () => T("Leeren Topf holen"), StationCommand.New(StationAction.TakePot));
            return (null, null);
        }

        var from = StationOf(pot);
        var next = stations.FindLift(from) ?? _belt!;
        Use(from, () => T($"{NameOf(pot)} aus '{from.DisplayName}' holen"), StationCommand.New(StationAction.TakePot, slot: pot.Slot), Move(pot, next));
        if (next != _belt)
            Carry(next, pot, from, _belt!);
        _inUse.Add(pot.Id);
        return (pot.Id, null);
    }

    // Das Rezept ist fertig. Ab jetzt darf jemand gebeten werden, den Topf zu leeren.
    public void Release(Guid potId) => _inUse.Remove(potId);

    // Hier steht kein Topf.
    public bool IsFree(Station station) => !_vessels.Values.Any(v => v.StationId == station.Id && v is { Kind: VesselKind.Pot, Slot: null });

    // Der Topf steht jetzt bei station.
    public IReadOnlyList<VesselState> PotMovedTo(Guid? potId, Station station) => potId is { } id ? [Move(_vessels[id], station)] : [];

    // Diese Zutat ist jetzt im Topf.
    public IReadOnlyList<VesselState> PotGets(Guid? potId, Guid productId, SoilLevel soil) => potId is { } id ? [Fill(_vessels[id], productId, soil)] : [];

    // ---- Dosen ----

    // Eine Fahrt vom Schrank zum Topf. Home, Slot: wohin die leere Dose danach kommt.
    public sealed record Trip(VesselState Box, Station Storage, Station Home, int Slot);

    // null = in diesem Schrank steht keine Dose, und es gibt auch sonst keine.
    public Trip? PlanTrip(Station storage, Guid productId)
    {
        // Erst Platz im Korb schaffen, solange noch keine Dose unterwegs ist. Das Band trägt immer nur eine.
        if (_dishwasher is not null && FindRackPlace(VesselKind.Box) is null)
            WashAndPutBoxesAway();
        if (FindBox(storage, productId) is null && InRack.Any(v => v.Kind == VesselKind.Box))
            WashAndPutBoxesAway(storage);
        if (FindBox(storage, productId) is null && BoxesIn(storage).FirstOrDefault() is { } dirty)
            WashByHand(dirty);
        if (FindBox(storage, productId) is not { } box)
            return null;

        return _dishwasher is not null && FindRackPlace(VesselKind.Box) is { } place
            ? new Trip(box, storage, _dishwasher, place)
            : new Trip(box, storage, storage, box.Slot!.Value);
    }

    public void Fetch(Trip trip, Func<string> text, StationCommand command, Guid productId, Func<string> productName, SoilLevel soil)
    {
        var next = stations.FindLift(trip.Storage) ?? _belt!;
        var filled = Move(Fill(trip.Box, productId, soil), next);
        Use(trip.Storage, text, command with { BoxSlot = trip.Box.Slot }, filled);
        if (next != _belt)
            Use(next, () => T($"Dose mit {productName()}: '{next.DisplayName}' bringt sie zum Band"), CarryCommand(trip.Storage, _belt!), Move(filled, _belt!));
    }

    // Wohin das Band die leere Dose bringt.
    public Station NextStop(Trip trip) => stations.FindLift(trip.Home) ?? trip.Home;

    // Die leere Dose steht vor dem nächsten Halt und kommt an ihren Platz.
    public void PutAway(Trip trip) => Store(Current(trip.Box), trip.Home, trip.Slot);

    // ---- Behälter mit Zutaten ----

    // Nach einem Not-Aus steht vielleicht noch ein Behälter mitten in der Küche.
    public void PutContainersBack(IReadOnlyDictionary<Guid, ProductDto> products)
    {
        foreach (var storage in stations)
            foreach (var item in storage.Contents.Where(i => i.IsOut))
                Add(new AskPerson(Section, () => T($"Behälter mit {RecipeMappings.NameOf(item.ProductId, products)} zurück in '{storage.DisplayName}' stellen, Fach {item.Slot}"))
                {
                    Container = new ContainerMove(storage.Id, item.ProductId, IsOut: false),
                    Cleared = PlacesToClear(storage.Id)
                });
    }

    // So viel ist nach den bisher geplanten Schritten noch darin.
    public decimal AmountLeft(Station storage, Guid productId) => storage.AmountOf(productId) - _taken.GetValueOrDefault((storage.Id, productId));

    // Wo etwas genau stehen geblieben ist, weiß niemand: Das Band hatte es, der Greifer oder der Aufzug.
    private IReadOnlyList<Guid> PlacesToClear(Guid lastSeen) => _belt is null ? [] :
        [lastSeen, .. stations.Where(s => s != _belt && s.Kind is StationKind.Gripper or StationKind.Lift).Select(s => s.Id), _belt.Id];

    // ---- Spülen und aufräumen ----

    // Alles, was herumsteht oder schmutzig ist, wird gespült und kommt an seinen Platz.
    public void CleanUp()
    {
        ClearTable(ingredients: null);
        Wash();
        foreach (var vessel in InRack)
            PutBack(vessel);

        // Nur ohne Spülmaschine. Mit ihr steht nie etwas Schmutziges im Schrank.
        var dirty = _vessels.Values.Where(v => !v.IsClean && v.Slot is not null && v.StationId != _dishwasher?.Id).OrderBy(v => v.Kind).ThenBy(v => v.Number).ToList();
        if (dirty.Count > 0)
            Ask(() => T($"Spülen und zurückstellen: {string.Join(", ", dirty.Select(NameOf))}"), dirty.Select(Clean).ToArray());
    }

    // Räumt weg, was vom letzten Mal noch herumsteht. Zurück kommt der Topf, wenn er für ingredients gleich wieder taugt.
    private VesselState? ClearTable(IReadOnlyCollection<Guid>? ingredients)
    {
        VesselState? reusable = null;
        foreach (var vessel in _vessels.Values.Where(v => v.Slot is null && !_inUse.Contains(v.Id)).OrderBy(v => v.Kind).ThenBy(v => v.Number).ToList())
        {
            var place = StationOf(vessel);
            // Mitten im Weg stehen geblieben (Not-Aus, Störung). Wo genau, sieht nur ein Mensch.
            if (vessel.Kind == VesselKind.Box || place.Kind.HasDrive() || _belt is null)
            {
                WashByHand(vessel);
                continue;
            }

            Ask(() => T($"{NameOf(vessel)} bei '{place.DisplayName}' leeren und leer wieder hinstellen"), vessel);
            var isOnForeignHob = place.Kind == StationKind.Hob && place.Id != Section.HobId;   // dort kocht gleich ein anderer
            if (reusable is null && ingredients is not null && !isOnForeignHob && Hygiene.CanReuse(vessel, ingredients, now))
                reusable = vessel;
            else
                Discard(vessel);
        }
        return reusable;
    }

    // Einen leeren, schmutzigen Topf zum Spülen bringen.
    private void Discard(VesselState pot)
    {
        if (_dishwasher is not null && FindRackPlace(VesselKind.Pot) is null)
            WashAndPutBoxesAway();
        if (_dishwasher is null || FindRackPlace(VesselKind.Pot) is not { } place)
        {
            WashByHand(pot);
            return;
        }
        Use(_belt!, () => T($"{NameOf(pot)} zu '{_dishwasher.DisplayName}'"),
            StationCommand.New(StationAction.MovePot, targetStationId: _dishwasher.Id, fromStationId: pot.StationId, isEmpty: true), Move(pot, _belt!));
        Store(Current(pot), _dishwasher, place);
    }

    private void WashAndPutBoxesAway(Station? neededBy = null)
    {
        Wash();
        // Töpfe bleiben im Korb: Auf dem Herd steht vielleicht gerade einer, und der nächste kommt gleich von hier.
        foreach (var box in InRack.Where(v => v.Kind == VesselKind.Box))
            PutBack(box, neededBy);
    }

    private void Wash()
    {
        var dirty = InRack.Where(v => !v.IsClean).ToList();
        if (dirty.Count > 0)
            Use(_dishwasher!, () => T($"Spülen: {string.Join(", ", dirty.Select(NameOf))}"),
                StationCommand.New(StationAction.Wash, seconds: DishRack.WashSeconds), dirty.Select(Clean).ToArray());
    }

    // Aus dem Korb in ein freies Fach.
    private void PutBack(VesselState vessel, Station? neededBy = null)
    {
        if (FindHome(vessel.Kind, neededBy) is not var (home, slot))
            return;   // nirgends Platz: bleibt im Korb
        Use(_dishwasher!, () => T($"{NameOf(vessel)} aus '{_dishwasher!.DisplayName}' holen"),
            StationCommand.New(vessel.Kind == VesselKind.Pot ? StationAction.TakePot : StationAction.TakeBox, slot: vessel.Slot), Move(vessel, _belt!));
        var next = stations.FindLift(home) ?? home;
        Use(_belt!, () => T($"{NameOf(vessel)} zu '{next.DisplayName}'"),
            StationCommand.New(vessel.Kind == VesselKind.Pot ? StationAction.MovePot : StationAction.MoveBox, targetStationId: next.Id), Move(vessel, _belt!));
        Store(Current(vessel), home, slot);
    }

    // Der Behälter steht auf dem Band vor home oder vor dem Aufzug dorthin.
    private void Store(VesselState vessel, Station home, int slot)
    {
        // Rohes darf nicht ungespült zwischen die Vorräte.
        if (vessel.Soil == SoilLevel.Raw && home.Kind != StationKind.Dishwasher)
        {
            WashByHand(vessel);
            return;
        }
        if (stations.FindLift(home) is { } lift)
            Carry(lift, vessel, _belt!, home);
        Use(home, () => T($"{NameOf(vessel)} in '{home.DisplayName}' stellen, Platz {slot}"), StationCommand.New(StationAction.Store, slot: slot),
            vessel with { StationId = home.Id, Slot = slot });
    }

    private void WashByHand(VesselState vessel)
    {
        if (vessel.Slot is not null)
        {
            Ask(() => T($"{NameOf(vessel)} spülen und zurück in '{StationOf(vessel).DisplayName}' stellen, Platz {vessel.Slot}"), Clean(vessel));
            return;
        }
        if (FindHome(vessel.Kind) is var (home, slot))
            Add(new AskPerson(Section, () => T($"{NameOf(vessel)} leeren, spülen und in '{home.DisplayName}' stellen, Platz {slot}"))
            {
                After = [Clean(vessel) with { StationId = home.Id, Slot = slot }],
                Cleared = PlacesToClear(vessel.StationId)
            });
    }

    // ---- Was ist wo? ----

    // Als Liste, weil sich der Stand beim Durchgehen ändert.
    private IReadOnlyList<VesselState> InRack =>
        _vessels.Values.Where(v => v.StationId == _dishwasher?.Id && v.Slot is not null).OrderBy(v => v.Kind).ThenBy(v => v.Number).ToList();

    private IEnumerable<VesselState> All(VesselKind kind) => _vessels.Values.Where(v => v.Kind == kind).OrderBy(v => v.Number);
    private IEnumerable<VesselState> BoxesIn(Station storage) => All(VesselKind.Box).Where(v => v.StationId == storage.Id && v.Slot is not null);

    private int? FindRackPlace(VesselKind kind) => DishRack.FindPlace(kind, InRack.Select(v => (v.Kind, v.Slot!.Value)));

    // Zuerst aus dem Korb, damit dort Platz wird.
    private VesselState? FindCleanPot() => All(VesselKind.Pot)
        .Where(v => v is { IsClean: true, Slot: not null })
        .OrderByDescending(v => v.StationId == _dishwasher?.Id).ThenBy(v => v.Slot).FirstOrDefault();

    // Lieber eine, in der dasselbe schon war, als eine saubere schmutzig zu machen.
    private VesselState? FindBox(Station storage, Guid productId) => BoxesIn(storage)
        .Where(v => Hygiene.CanReuse(v, [productId], now)).OrderBy(v => v.IsClean).ThenBy(v => v.Slot).FirstOrDefault();

    // Dosen dorthin, wo am wenigsten stehen. So hat jeder Schrank welche. neededBy: Dieser braucht jetzt eine.
    private (Station Home, int Slot)? FindHome(VesselKind kind, Station? neededBy = null)
    {
        var homes =
            from station in stations
            where kind == VesselKind.Pot ? station.Kind == StationKind.PotStorage : station.Kind.IsStorage()
            where stations.FindAccess(station) is null or { IsConnected: true }
            let slots = _vessels.Values.Where(v => v.StationId == station.Id).Select(v => v.Slot).OfType<int>().ToList()
            let free = station.FreeSlots(slots).FirstOrDefault()
            where free > 0
            orderby slots.Count, station == neededBy descending
            select ((Station, int)?)(station, free);
        return homes.FirstOrDefault();
    }

    private Station StationOf(VesselState vessel) => stations.First(s => s.Id == vessel.StationId);

    // Seit vessel gelesen wurde, ist er vielleicht schon weitergefahren.
    private VesselState Current(VesselState vessel) => _vessels[vessel.Id];

    private static string NameOf(VesselState vessel) =>
        vessel.Kind == VesselKind.Pot ? T($"Topf {vessel.Number}") : T($"Dose {vessel.Number}");

    // ---- Neuer Stand ----

    private static VesselState Move(VesselState vessel, Station station) => vessel with { StationId = station.Id, Slot = null };
    private static VesselState Clean(VesselState vessel) => vessel with { Soil = SoilLevel.Clean, Contents = [], UsedAt = null };

    private VesselState Fill(VesselState vessel, Guid productId, SoilLevel soil) => vessel with
    {
        Soil = (SoilLevel)Math.Max((int)vessel.Soil, (int)soil),
        Contents = vessel.Contents.Contains(productId) ? vessel.Contents : [.. vessel.Contents, productId],
        UsedAt = now
    };

    // ---- Schritte ----

    private static StationCommand CarryCommand(Station from, Station to) =>
        StationCommand.New(StationAction.Carry, fromStationId: from.Id, targetStationId: to.Id);

    // Vor der Luke eines Schranks steht er noch im Aufzug: Eingeräumt ist er erst nach Store.
    private void Carry(Station lift, VesselState vessel, Station from, Station to) =>
        Use(lift, () => T($"'{lift.DisplayName}' bringt {NameOf(vessel)} zu '{to.DisplayName}'"), CarryCommand(from, to), Move(vessel, to == _belt ? to : lift));

    private void Use(Station station, Func<string> text, StationCommand command, params VesselState[] after) =>
        Add(new UseStation(Section, text, station.Id, command) { After = after });

    private void Ask(Func<string> text, params VesselState[] after) => Add(new AskPerson(Section, text) { After = after });

    // Alles, was action plant, läuft schon, während of noch läuft, und ist fertig, wenn of fertig ist. Den Herd braucht es dafür nicht:
    // Schrank, Aufzug und Band kommen ohne ihn aus.
    public void PlanAhead(PlannedStep of, Action action)
    {
        _ahead = [];
        action();
        var steps = _ahead;
        _ahead = null;

        // Nur der erste wartet auf den richtigen Moment, die anderen kommen gleich nach ihm dran.
        Headstart? headstart = new(of, TimeSpan.FromTicks(steps.Sum(s => s.Estimate.Ticks)));
        foreach (var step in steps)
        {
            add(step with { Needs = step.Needs.Where(id => id != step.Section.HobId).ToHashSet(), Headstart = headstart });
            headstart = null;
        }
    }

    // Hier kommt jeder Schritt vorbei, auch die vom RecipePlan. Merkt sich den neuen Stand und trägt ein, was der Schritt
    // für sich allein braucht: seinen Herd, die beteiligten Stationen, Töpfe und Dosen und wo diese vorher und nachher stehen.
    // Zurück kommt der Schritt, wie er in der Liste steht.
    public PlannedStep Add(PlannedStep step)
    {
        var needs = new HashSet<Guid?> { step.Section.HobId };
        if (step is UseStation work)
            needs.UnionWith([work.StationId, work.Command.FromStationId, work.Command.TargetStationId, .. work.Blocks]);
        if (step is UseStation { Takes: { } takes })
            _taken[(takes.StationId, takes.ProductId)] = _taken.GetValueOrDefault((takes.StationId, takes.ProductId)) + takes.Amount;
        foreach (var vessel in step.After)
        {
            needs.UnionWith([vessel.Id, _vessels[vessel.Id].StationId, vessel.StationId]);
            _vessels[vessel.Id] = vessel;
        }
        step = step with { Needs = needs.OfType<Guid>().ToHashSet() };
        if (_ahead is not null)
            _ahead.Add(step);
        else
            add(step);
        return step;
    }
}
