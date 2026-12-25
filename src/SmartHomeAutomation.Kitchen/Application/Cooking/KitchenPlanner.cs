using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Verteilt die Maschinenrezepte eines Jobs auf die Küche, die gerade aufgebaut ist. Das Ergebnis ist die Checkliste, die der
// KitchenRunner abarbeitet und die 3D-Ansicht und die Job-Seite anzeigen.
//
// Was keine Station kann, macht ein Mensch (AskPerson), ohne Maschinenrezept also alles. So funktioniert die Steuerung mit
// einer einzigen Station genauso wie mit einer vollen Küche, und jede neue Station nimmt einem ein Stück Handarbeit ab.
//
// Reine Rechnung ohne Datenbank und MQTT, deshalb gut zu testen.
internal static class KitchenPlanner
{
    // Erwartet einen Job mit Items und Recipe, alles darin geladen (siehe RunPreparation).
    public static IReadOnlyList<PlannedStep> Plan(
        Job job, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products, DateTime now)
    {
        var steps = new List<PlannedStep>();
        var timeline = new Timeline();
        var dishes = new DishPlan(stations, now, step =>
        {
            steps.Add(step);
            timeline.Add(step);
        });

        dishes.PutContainersBack(products);
        var places = FindHobs(stations).Select(hob => new CookingPlace(hob)).ToList();
        var waiting = new Queue<JobItem>(job.Items.OrderBy(i => i.Recipe.Name));

        // Immer den Platz ein Stück weiter planen, der als Nächstes Zeit hat, oder für den gleich etwas geholt werden muss. Ist sein Rezept fertig, bekommt er das nächste.
        while (places.Where(p => !p.IsFree || waiting.Count > 0).MinBy(p => timeline.FreeAt(p.HobId) - p.Lead) is { } next)
        {
            if (next.IsFree)
            {
                next.Recipe?.MakeRoom();
                next.Recipe = new RecipePlan(waiting.Dequeue(), next, places, stations, products, dishes);
            }
            next.Recipe!.PlanNext();
        }
        return steps;
    }

    // So viele Töpfe wie Herde können gleichzeitig kochen. Dafür muss das Band sie fahren, und die Küche muss sie an ihren
    // Nummern auseinanderhalten können. Sonst gibt es nur einen Platz, und die Rezepte kommen nacheinander dran.
    private static IReadOnlyList<Station?> FindHobs(IReadOnlyList<Station> stations)
    {
        // Zuerst die, an denen der Topf zum Würzen stehen bleiben kann.
        var hobs = stations.Where(s => s.Kind == StationKind.Hob)
            .OrderByDescending(hob => stations.Count(s => s.Kind.HasArm() && SwingArm.Reaches(s.Placement, hob.Placement)))
            .ToList();
        var connected = hobs.Where(hob => stations.FindAccess(hob) is { IsConnected: true }).ToList();
        var pots = stations.SelectMany(s => s.Vessels).Count(v => v.Kind == VesselKind.Pot);
        if (pots > 1 && connected.Count > 1)
            return connected.Take(pots).ToList();
        return [connected.FirstOrDefault() ?? hobs.FirstOrDefault()];
    }

    // Spülen und wegräumen, ohne zu kochen. Leer = es ist schon alles sauber und an seinem Platz.
    public static IReadOnlyList<PlannedStep> PlanCleaning(
        IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products, DateTime now)
    {
        var steps = new List<PlannedStep>();
        var dishes = new DishPlan(stations, now, steps.Add);
        dishes.PutContainersBack(products);
        dishes.CleanUp();
        return steps;
    }

    // Was vor dem Start noch im Weg ist. Lieber vorher alles auf einmal nennen als mitten im Kochen stehen bleiben.
    public static IReadOnlyList<string> FindProblems(
        IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products,
        Func<Guid, StationState?> getState)
    {
        if (plan.Count == 0)
            return [T("Der Job hat keine Schritte.")];

        var problems = new List<string>();
        foreach (var work in plan.OfType<UseStation>().GroupBy(s => s.StationId))
        {
            var station = stations.First(s => s.Id == work.Key);
            var needed = work.Where(s => s.Command.Action == StationAction.Dose).Sum(s => s.Command.Amount ?? 0);

            if (getState(station.Id) is not { } state)
                problems.Add(stations.FirstOrDefault(s => s.Id == station.ControllerId) is { } controller
                    ? T($"'{station.DisplayName}' meldet sich nicht. Läuft die Steuerung '{controller.DisplayName}'?")
                    : T($"'{station.DisplayName}' meldet sich nicht."));
            else if (state.Error is not null)
                problems.Add(T($"'{station.DisplayName}' hat eine Störung: {T(state.Error)}"));
            else if (state.Pressure <= 0)
                problems.Add(T($"'{station.DisplayName}' hat keinen Wasserdruck. Ist der Absperrhahn auf?"));
            else if (state.Level < needed)
                problems.Add(T($"'{station.DisplayName}' reicht nicht: {state.Level:0.###} von {needed:0.###} da. Auffüllen."));

        }
        problems.AddRange(FindMissingContents(plan, stations, products));
        problems.AddRange(FindUnconnected(plan, stations));
        problems.AddRange(FindTooHeavy(plan, stations, products));
        return problems;
    }

    // Was in den Schränken liegt, weiß die Steuerung selbst, nicht das Gerät.
    private static IEnumerable<string> FindMissingContents(
        IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products) =>
        from takes in plan.OfType<UseStation>().Select(s => s.Takes).OfType<TakenAmount>()
        group takes.Amount by (takes.StationId, takes.ProductId) into taken
        let storage = stations.First(s => s.Id == taken.Key.StationId)
        let needed = taken.Sum()
        let there = storage.AmountOf(taken.Key.ProductId)
        where there < needed
        select T($"In '{storage.DisplayName}' fehlt {RecipeMappings.NameOf(taken.Key.ProductId, products)}: {there:0.###} von {needed:0.###} da.");

    // Zu weit weg vom Band, oder zu hoch und kein Aufzug daneben.
    private static IEnumerable<string> FindUnconnected(IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations)
    {
        var used = plan.OfType<UseStation>().SelectMany(s => new[] { s.StationId, s.Command.TargetStationId }).ToHashSet();
        var belt = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);
        foreach (var station in stations.Where(s => used.Contains(s.Id)))
        {
            if (stations.FindAccess(station)?.Kind == BeltAccessKind.TooFar)
                yield return T($"'{belt!.DisplayName}' kommt nicht bis '{station.DisplayName}'. Höchstens {BeltTrack.Reach} m neben das Band stellen.");
            else if (stations.FindAccess(station)?.Kind == BeltAccessKind.NeedsLift)
                yield return T($"'{station.DisplayName}' ist nicht auf Höhe von '{belt!.DisplayName}'. Einen Aufzug ans Band stellen, direkt neben '{station.DisplayName}'.");
        }
    }

    // Rechnet mit, wie der Topf immer schwerer wird. Was ein Mensch von Hand zugibt, ist nicht dabei.
    private static IEnumerable<string> FindTooHeavy(
        IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var heaviest = new Dictionary<Guid, double>();   // Station mit Motor → Gramm
        var pots = new Dictionary<Guid, double>();       // Herd → Gramm des Topfs, der dort kocht
        var box = Weight.Box;
        foreach (var step in plan.OfType<UseStation>())
        {
            var (stationId, command, hobId) = (step.StationId, step.Command, step.Section.HobId);
            var pot = pots.GetValueOrDefault(hobId, Weight.Pot);
            switch (command.Action)
            {
                case StationAction.TakePot:
                    pot = Weight.Pot;
                    break;
                case StationAction.Dose:
                    pot += GramsOf(command, command.ProductId ?? stations.First(s => s.Id == stationId).ProductId);
                    break;
                case StationAction.Drain:
                    pot -= (double)command.Amount!.Value;
                    break;
                case StationAction.Fetch or StationAction.TakeContainer:
                    box = Weight.Box + GramsOf(command, command.ProductId);
                    break;
                case StationAction.Carry:
                    Lifts(stationId, step.After.Any(v => v.Kind == VesselKind.Pot) ? pot : box);
                    break;
                case StationAction.EmptyBox:
                    Lifts(stationId, box);
                    var poured = step.Takes is { } takes ? GramsOf(command, takes.ProductId) : box - Weight.Box;
                    pot += poured;
                    box -= poured;
                    break;
                case StationAction.MoveBox:
                    Lifts(stationId, box);
                    break;
                case StationAction.MovePot:
                    if (command.IsEmpty == true)
                        pot = Weight.Pot;
                    Lifts(stationId, pot);
                    break;
            }
            pots[hobId] = pot;
        }

        return
            from station in stations
            where heaviest.ContainsKey(station.Id) && heaviest[station.Id] / 1000 > station.MaxLoadKg
            select T($"Der Motor von '{station.DisplayName}' ist zu schwach: Er bewegt höchstens {station.MaxLoadKg:0.0} kg, hier werden es {heaviest[station.Id] / 1000:0.0} kg.");

        void Lifts(Guid id, double grams) => heaviest[id] = Math.Max(heaviest.GetValueOrDefault(id), grams);

        double GramsOf(StationCommand command, Guid? productId) =>
            (double)command.Amount!.Value * Weight.GramsPer(products.GetValueOrDefault(productId!.Value)?.DefaultUnit);
    }
}
