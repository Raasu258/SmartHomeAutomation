using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Plant ein Rezept, Stück für Stück: PlanNext hängt immer nur einen Maschinenschritt an die Checkliste. Dazwischen kommen die
// Rezepte auf den anderen Herden dran (siehe KitchenPlanner.Plan). Merkt sich dafür, wo der eigene Topf steht.
internal sealed class RecipePlan
{
    private static readonly TimeSpan TypicalTrip = TimeSpan.FromSeconds(75);   // eine Zutat holen, im Durchschnitt

    private readonly JobItem _item;
    private readonly Recipe _recipe;
    private readonly CookingPlace _place;
    private readonly IReadOnlyList<CookingPlace> _allPlaces;
    private readonly IReadOnlyList<Station> _stations;
    private readonly IReadOnlyDictionary<Guid, ProductDto> _products;
    private readonly DishPlan _dishes;
    private readonly Station? _transporter;
    private readonly Queue<(Action Plan, MachineStep? Step)> _parts = [];   // was noch zu planen ist
    private PlannedStep? _resting;   // der Topf heizt oder ruht gerade, und danach kommt noch nichts

    private Guid? _potId;          // null = kein Topfschrank, also auch keine Nummern
    private Guid? _potAt;          // null = wartet auf dem Band, oder es gibt noch keinen
    private bool _isJustEmptied;   // derselbe Topf wie beim letzten Rezept

    private readonly PotEstimate _content = new();

    // allPlaces: alle Plätze der Küche, auch der eigene.
    public RecipePlan(JobItem item, CookingPlace place, IReadOnlyList<CookingPlace> allPlaces, IReadOnlyList<Station> stations,
        IReadOnlyDictionary<Guid, ProductDto> products, DishPlan dishes)
    {
        (_item, _recipe, _place, _allPlaces, _stations, _products, _dishes) = (item, item.Recipe, place, allPlaces, stations, products, dishes);
        _transporter = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);

        if (_recipe.MachineRecipe is not { } machine)
        {
            _parts.Enqueue((AddStepsByHand, null));
            return;
        }
        _parts.Enqueue((() =>
        {
            TakePot();
            var unused = machine.FindUnused(_recipe).ToList();
            if (unused.Count > 0)
                Remind(() => unused.Select(rest => Describe(rest.ProductId, rest.Amount, rest.Unit)));
        }, null));
        foreach (var step in machine.Steps.OrderBy(s => s.Order))
            _parts.Enqueue((() => Add(step), step));
        _parts.Enqueue((Serve, null));
    }

    public bool IsDone => _parts.Count == 0;

    public void PlanNext()
    {
        BeginSection();
        _parts.Dequeue().Plan();
    }

    // Kommt als Nächstes etwas aus einem Schrank, während der Topf noch heizt, wird es schon vorher geholt.
    public TimeSpan Lead => _parts.TryPeek(out var next) && next.Step is { Kind: MachineStepKind.Dose } step && CanFetchAhead(step) ? TypicalTrip : TimeSpan.Zero;

    private bool CanFetchAhead(MachineStep step) =>
        _resting is not null && _potAt == _place.HobId && FindGripper() is not null
        && _products.GetValueOrDefault(step.ProductId!.Value) is { } product && FindSeasoner(product.Id) is null && FindDoser(product.Id) is null;

    // Danach kommt hier das nächste Rezept. Einen Topf mit Nummer lässt DishPlan leeren, von einem ohne weiß es nichts.
    public void MakeRoom()
    {
        BeginSection();
        if (_potId is null)
            Ask(() => T($"'{_recipe.DisplayName}' ist fertig. Essen entnehmen."));
    }

    private void BeginSection(CookingStep? step = null) => _dishes.Section = new PlanSection(_recipe, step, _place.HobId);

    private void TakePot()
    {
        if (_transporter is null)
            return;
        (_potId, _potAt) = _dishes.TakePot(_recipe.Ingredients.Select(i => i.ProductId).ToHashSet());
        _isJustEmptied = _potAt is not null;

        StepAside();   // auf dem Band darf er nicht warten
    }

    // Fertig. Ist keine Ausgabe frei, bleibt der Topf auf dem Herd, bis ihn jemand leert.
    private void Serve()
    {
        if ((FindNearest(StationKind.Serving, s => _potId is null || _dishes.IsFree(s))) is { } serving)
            BringPotTo(serving);
        if (_potId is { } pot)
            _dishes.Release(pot);
        _potAt = null;
    }

    // Neue Art von Schritt = neuer Fall hier: Welche Station macht das, und was steht in der Checkliste?
    private void Add(MachineStep step)
    {
        BeginSection(_recipe.CookingSteps.FirstOrDefault(s => s.Order == step.RecipeStep));
        var ahead = step.Kind == MachineStepKind.Dose && CanFetchAhead(step) ? _resting : null;
        _resting = null;

        // Zusätze am Ende der Zeile. Funktionen, weil sie erst beim Anzeigen übersetzt werden (siehe PlannedStep).
        string? Instruction() => _recipe.Translate(step.Instruction);
        string Note() => Instruction() is { } note ? $". {note}" : "";
        string Power() => step.Power is { } percent ? T($", {percent} % Leistung") : "";
        string Hold() => step.Seconds > 0 ? T($", {FormatTime(step.Seconds)} halten") : "";

        switch (step.Kind)
        {
            case MachineStepKind.Dose:
                if (!TryDose(step, Note, ahead))
                    AskFor(step.ProductId!.Value, () => T($"Von Hand zugeben: {Describe(step)}") + Note());
                break;

            case MachineStepKind.Heat:
                UseOrAsk(_place.Hob, () => T($"Auf {step.TargetTemperature} °C erhitzen") + Hold() + Power() + Note(),
                    StationCommand.New(StationAction.Heat, targetTemperature: step.TargetTemperature, seconds: step.Seconds, power: step.Power),
                    _content.HeatUp(step.TargetTemperature!.Value, step.Power));
                break;

            case MachineStepKind.Mix:
                UseOrAsk(FindNearest(StationKind.Mixer), () => T($"{FormatTime(step.Seconds)} rühren") + Power() + Note(),
                    StationCommand.New(StationAction.Mix, seconds: step.Seconds, power: step.Power));
                break;

            case MachineStepKind.Wait:
                StepAside();
                _resting = _dishes.Add(new WaitTime(_dishes.Section, () => T($"{FormatTime(step.Seconds)} warten") + Note(), TimeSpan.FromSeconds(step.Seconds)));
                break;

            case MachineStepKind.Drain:
                PourOffWater(Note);
                break;

            case MachineStepKind.Manual:
                AskFor(step.ProductId, () => step.ProductId is null ? Instruction()!
                    : step.Instruction is null ? T($"Von Hand zugeben: {Describe(step)}")
                    : $"{Instruction()}: {Describe(step)}");
                break;

            default:
                throw new InvalidOperationException($"Unbekannte Art {step.Kind}.");
        }
    }

    // Ohne Maschinenrezept weiß niemand, was eine Station tun soll. Der Job funktioniert trotzdem, als Checkliste.
    private void AddStepsByHand()
    {
        var used = _recipe.CookingSteps.SelectMany(s => s.UsedIngredients).ToLookup(u => u.IngredientId, u => u.Amount);
        var unused = _recipe.Ingredients.Where(i => used[i.Id].Sum() < i.Amount).ToList();
        if (unused.Count > 0)
            Remind(() => unused.Select(i => Describe(i.ProductId, i.Amount - used[i.Id].Sum(), i.Unit)));

        foreach (var step in _recipe.CookingSteps.OrderBy(s => s.Order))
        {
            BeginSection(step);
            Ask(() => Describe(step));
        }
    }

    // "Kochen (200 g Nudeln, 10 min). Gelegentlich umrühren"
    private string Describe(CookingStep step)
    {
        var ingredients = step.UsedIngredients
            .Select(u => (u.Amount, Ingredient: _recipe.Ingredients.First(i => i.Id == u.IngredientId)))
            .Select(x => Describe(x.Ingredient.ProductId, x.Amount, x.Ingredient.Unit))
            .Order();   // die Datenbank verspricht keine Reihenfolge
        var time = step.Duration > TimeSpan.Zero ? FormatTime((int)step.Duration.TotalSeconds) : null;
        var details = string.Join(", ", ingredients.Append(time).OfType<string>());
        return $"{_recipe.Translate(step.Name)}{(details == "" ? "" : $" ({details})")}{(step.Description is null ? "" : $". {_recipe.Translate(step.Description)}")}";
    }

    // Kein Schritt erwähnt diese Zutaten (ganz). Lieber am Anfang daran erinnern als weglassen.
    private void Remind(Func<IEnumerable<string>> ingredients) =>
        Ask(() => T($"Bereitlegen, kein Schritt gibt es zu: {string.Join(", ", ingredients())}"));

    // ahead: Währenddessen darf es schon geholt werden.
    private bool TryDose(MachineStep step, Func<string> note, PlannedStep? ahead)
    {
        // Umrechnen kann scheitern: 1 EL Mehl lässt sich nicht in Gramm sagen.
        if (_products.GetValueOrDefault(step.ProductId!.Value) is not { } product
            || !MeasuringUnitConversion.TryConvert(Scale(step.Amount!.Value), step.Unit!.Value, product.DefaultUnit, out var amount))
            return false;

        amount = decimal.Round(amount, Quantity.Scale);
        if (amount <= 0)
            return false;

        string Text() => T($"{amount:0.###} {product.DefaultUnit.ToLabel()} {product.Name} dosieren") + note();

        var isFrozen = _stations.Any(s => s.Kind.IsStorage() && s.IsFrozen(product.Id));
        _content.Add((double)amount * Weight.GramsPer(product.DefaultUnit), Weight.IsLiquid(product.DefaultUnit), isFrozen);

        // Am liebsten dort, wo der Topf auf dem Herd stehen bleiben kann: aus Gewürzkarussell oder Auslauf.
        if (_place.Hob is { } hob && FindSeasoner(product.Id) is { } seasoner)
        {
            BringPotTo(hob);
            var slot = seasoner.SlotOf(product.Id);   // null = Wasser aus der Leitung
            Use(seasoner, Text, StationCommand.New(StationAction.Dose, amount: amount, targetStationId: hob.Id,
                productId: slot is null ? null : product.Id, unit: product.DefaultUnit, slot: slot), PotGets(product.Id));
            return true;
        }

        if (FindDoser(product.Id) is not { } doser)
            return TryFetch(product, amount, note, ahead);

        BringPotTo(doser);
        Use(doser, Text, StationCommand.New(StationAction.Dose, amount: amount), PotGets(product.Id));
        return true;
    }

    // Gewürzkarussell oder Auslauf, dessen Arm über den eigenen Herd reicht.
    private Station? FindSeasoner(Guid productId) => _place.Hob is not { } hob ? null : _stations.FirstOrDefault(s =>
        s.Kind.HasArm() && SwingArm.Reaches(s.Placement, hob.Placement) && (s.ProductId == productId || s.AmountOf(productId) > 0));

    private Station? FindDoser(Guid productId) => _stations.FirstOrDefault(s => s.Kind.Doses() && !s.Kind.HasArm() && s.ProductId == productId);

    // Kein eigener Dosierer, aber in einem Schrank vorhanden: Die Zutat kommt in einer Dose zum Topf. Der bleibt stehen.
    private bool TryFetch(ProductDto product, decimal amount, Func<string> note, PlannedStep? ahead)
    {
        // Eine ganze Zwiebel in den Topf zu kippen hilft niemandem, die muss erst jemand schneiden.
        if (product.Food?.Dosing is null or DosingKind.NotDosable)
            return false;

        // Liegt sie in mehreren, dann aus dem mit dem größten Vorrat.
        var storage = _stations.Where(s => s.Kind.IsStorage() && s.AmountOf(product.Id) > 0).MaxBy(s => s.AmountOf(product.Id));
        if (_transporter is null || storage is null)
            return false;

        // Mit einem Greifer steht der Topf dafür auf dem Herd, nur dort kommt er hin.
        var gripper = FindGripper();
        if (gripper is not null)
        {
            BringPotTo(_place.Hob!);
            if (IsUsedDirectly(storage, product))
            {
                PourFromContainer(gripper, storage, product, amount, note, ahead);
                return true;
            }
        }
        else if (_potAt is null)
        {
            if ((_place.Hob ?? FindNearest(StationKind.Mixer) ?? FindNearest(StationKind.Serving)) is not { } place)
                return false;
            BringPotTo(place);
        }

        // Was nicht in eine Dose passt, kommt in mehreren.
        var most = decimal.Round((decimal)(Weight.MaxInBox / Weight.GramsPer(product.DefaultUnit)), Quantity.Scale);
        for (var rest = amount; rest > 0; rest -= most)
        {
            var portion = Math.Min(rest, most);
            DishPlan.Trip? trip = null;
            Ahead(ahead, () =>
            {
                trip = _dishes.PlanTrip(storage, product.Id);
                if (trip is null)
                    return;
                _dishes.Fetch(trip, () => T($"{portion:0.###} {product.DefaultUnit.ToLabel()} {product.Name} aus '{storage.DisplayName}' holen") + note(),
                    StationCommand.New(StationAction.Fetch, amount: portion, productId: product.Id, unit: product.DefaultUnit,
                        isFrozen: storage.IsFrozen(product.Id), slot: storage.SlotOf(product.Id)),
                    product.Id, () => product.Name, SoilOf(product.Id));
                if (gripper is not null)
                    MoveBox(_stations.FindLift(storage) ?? storage, _place.Hob!, () => T($"Dose mit {product.Name} zu '{_place.Hob!.DisplayName}'"));
            });
            ahead = null;   // für die zweite Dose ist das Band erst frei, wenn die erste leer ist
            if (trip is null)
            {
                AskFor(product.Id, () => T($"Von Hand zugeben: {portion:0.###} {product.DefaultUnit.ToLabel()} {product.Name}. In '{storage.DisplayName}' steht keine Dose") + note());
                continue;
            }
            var nextStop = _dishes.NextStop(trip);
            if (gripper is null)
            {
                Use(_transporter, () => T($"Dose mit {product.Name} in den Topf leeren"),
                    StationCommand.New(StationAction.EmptyBox, targetStationId: _potAt, fromStationId: nextStop.Id), PotGets(product.Id));
            }
            else
            {
                Use(gripper, () => T($"Dose mit {product.Name} in den Topf leeren"),
                    StationCommand.New(StationAction.EmptyBox, targetStationId: _place.Hob!.Id, fromStationId: _transporter.Id), PotGets(product.Id));
                MoveBox(_place.Hob!, nextStop, () => T($"Leere Dose zu '{nextStop.DisplayName}'"));
            }
            _dishes.PutAway(trip);
        }
        return true;
    }

    // Heizen und Pumpen zugleich geht nicht, weil beides den Herd braucht (PlannedStep.Needs).
    private void PourOffWater(Func<string> note)
    {
        if (_place.Hob is not { } hob
            || _stations.FirstOrDefault(s => s.Kind == StationKind.Drain && DrainArm.Reaches(s.Placement, hob.Placement)) is not { } drain)
        {
            StepAside();
            Ask(() => T("Wasser von Hand abgießen, am Herd fehlt ein Abgießer") + note());
            _content.Drain();
            return;
        }

        BringPotTo(hob);
        CoolDown(hob);
        var amount = _content.Drain();
        // Der Arm liegt dabei quer unter der Schiene des Greifers. Der darf so lange auch zum anderen Herd nicht fahren.
        _resting = _dishes.Add(new UseStation(_dishes.Section, () => T($"Etwa {amount:0} ml Wasser abgießen") + note(), drain.Id,
            StationCommand.New(StationAction.Drain, amount: amount, unit: MeasuringUnit.Milliliter, targetStationId: hob.Id))
        {
            Blocks = _stations.Where(s => s.Kind == StationKind.Gripper).Select(s => s.Id).ToList()
        });
    }

    // Stoppt nebenbei das Garen, wie das Abschrecken im Sieb.
    private void CoolDown(Station hob)
    {
        var amount = _content.WaterToCoolDown;
        if (amount == 0)
            return;
        _content.Add((double)amount, isLiquid: true, isFrozen: false);
        string Text() => T($"{amount:0} ml kaltes Wasser zum Abkühlen, sonst dampft es im Schlauch");

        if (_stations.FirstOrDefault(s => s.Kind == StationKind.Spout && SwingArm.Reaches(s.Placement, hob.Placement)) is { ProductId: { } water } spout
            && _products.GetValueOrDefault(water) is { } product
            && MeasuringUnitConversion.TryConvert(amount, MeasuringUnit.Milliliter, product.DefaultUnit, out var converted))
            Use(spout, Text, StationCommand.New(StationAction.Dose, amount: converted, targetStationId: hob.Id, unit: product.DefaultUnit), PotGets(water));
        else
            Ask(Text);
    }

    private Station? FindGripper() => _place.Hob is { } hob && _transporter is not null
        ? _stations.FirstOrDefault(s => s.Kind == StationKind.Gripper && GripperRail.Reaches(s.Placement, hob.Placement))
        : null;

    // Gefrorenes rieselt und wäre in einer Dose nur unnötig umgefüllt. Milch oder Mehl bleiben im Schrank: Über dem Dampf würde Mehl
    // klumpen, und aus einem vollen Milchbehälter gießt niemand sauber 200 ml.
    private static bool IsUsedDirectly(Station storage, ProductDto product) =>
        storage.IsFrozen(product.Id) && product.Food?.Dosing == DosingKind.Granular
        && (double)storage.AmountOf(product.Id) * Weight.GramsPer(product.DefaultUnit) <= Weight.MaxInContainer;

    // Der Behälter selbst fährt zum Topf, der Greifer schüttet mit seiner Waage genau so viel aus wie nötig, und er fährt gleich wieder
    // zurück. Das dauert etwa eine Minute, so schnell taut nichts auf. Keine Dose, die danach gespült werden muss.
    private void PourFromContainer(Station gripper, Station storage, ProductDto product, decimal amount, Func<string> note, PlannedStep? ahead)
    {
        var (belt, hob, slot) = (_transporter!, _place.Hob!, storage.SlotOf(product.Id)!.Value);
        var exit = _stations.FindLift(storage) ?? belt;   // hier steht er, wenn der Schrank ihn herausgegeben hat

        Ahead(ahead, () =>
        {
            Use(storage, () => T($"Behälter mit {product.Name} aus '{storage.DisplayName}' holen"),
                StationCommand.New(StationAction.TakeContainer, amount: Math.Max(amount, _dishes.AmountLeft(storage, product.Id)), productId: product.Id,
                    unit: product.DefaultUnit, isFrozen: true, slot: slot, targetStationId: exit.Id),
                container: new ContainerMove(storage.Id, product.Id, IsOut: true));
            if (exit != belt)
                Use(exit, () => T($"'{exit.DisplayName}' bringt den Behälter mit {product.Name} zu '{belt.DisplayName}'"),
                    StationCommand.New(StationAction.Carry, fromStationId: storage.Id, targetStationId: belt.Id));

            MoveBox(exit == belt ? storage : exit, hob, () => T($"Behälter mit {product.Name} zu '{hob.DisplayName}'"));
        });
        Use(gripper, () => T($"{amount:0.###} {product.DefaultUnit.ToLabel()} {product.Name} in den Topf schütten") + note(),
            StationCommand.New(StationAction.EmptyBox, amount: amount, unit: product.DefaultUnit, targetStationId: hob.Id, fromStationId: belt.Id),
            PotGets(product.Id), takes: new TakenAmount(storage.Id, product.Id, amount));

        var back = exit == belt ? storage : exit;
        MoveBox(hob, back, () => T($"Behälter mit {product.Name} zu '{back.DisplayName}'"));
        if (exit != belt)
            Use(exit, () => T($"'{exit.DisplayName}' bringt den Behälter mit {product.Name} zu '{storage.DisplayName}'"),
                StationCommand.New(StationAction.Carry, fromStationId: belt.Id, targetStationId: storage.Id));
        Use(storage, () => T($"Behälter mit {product.Name} in '{storage.DisplayName}' stellen, Fach {slot}"),
            StationCommand.New(StationAction.Store, slot: slot, isFrozen: true, fromStationId: exit.Id),
            container: new ContainerMove(storage.Id, product.Id, IsOut: false));
    }

    private void Ahead(PlannedStep? of, Action plan)
    {
        if (of is null)
            plan();
        else
            _dishes.PlanAhead(of, plan);
    }

    private void MoveBox(Station from, Station target, Func<string> text)
    {
        var track = BeltTrack.Of(_transporter!.Placement);
        var ((fromX, fromZ), (toX, toZ)) = (track.ClosestTo(from.Placement.X, from.Placement.Z), track.ClosestTo(target.Placement.X, target.Placement.Z));
        _dishes.Add(new UseStation(_dishes.Section, text, _transporter.Id, StationCommand.New(StationAction.MoveBox, targetStationId: target.Id))
        {
            Distance = Math.Sqrt(Math.Pow(toX - fromX, 2) + Math.Pow(toZ - fromZ, 2))
        });
    }

    private SoilLevel SoilOf(Guid productId) => Hygiene.SoilOf(_products.GetValueOrDefault(productId));
    private IReadOnlyList<VesselState> PotGets(Guid productId) => _dishes.PotGets(_potId, productId, SoilOf(productId));

    private void UseOrAsk(Station? station, Func<string> text, StationCommand command, TimeSpan heatUp = default)
    {
        if (station is null)
        {
            StepAside();
            Ask(text);
            return;
        }
        BringPotTo(station);
        var step = Use(station, text, command, heatUp: heatUp);
        if (command.Action == StationAction.Heat)
            _resting = step;
    }

    private void BringPotTo(Station station)
    {
        if (_potAt == station.Id && !_isJustEmptied)
            return;

        // Steht dort noch ein anderer Topf, fährt der erst zurück auf seinen Herd. Der ist immer frei, also geht das immer.
        _allPlaces.Select(p => p.Recipe).FirstOrDefault(r => r != this && r?._potAt == station.Id)?.GoHome();

        if (_transporter is null)
            Ask(() => T($"Topf zu '{station.NameOf(_products)}' stellen"));
        else
            Use(_transporter, () => T($"Topf zu '{station.NameOf(_products)}'"), StationCommand.New(StationAction.MovePot, targetStationId: station.Id,
                fromStationId: _potAt, isEmpty: _isJustEmptied ? true : null), _dishes.PotMovedTo(_potId, station));
        (_potAt, _isJustEmptied) = (station.Id, false);
    }

    // Der Topf steht jetzt nur herum. Kocht noch ein zweiter, wartet er dafür auf seinem eigenen Herd: Band und Rührer
    // gehören beiden, und Grieß klumpt, wenn der Rührer erst in sechs Minuten frei wird.
    private void StepAside()
    {
        if (_allPlaces.Count > 1)
            BringPotTo(_place.Hob!);
    }

    private void GoHome()
    {
        var section = _dishes.Section;   // gehört gerade noch dem anderen
        BeginSection();
        BringPotTo(_place.Hob!);        // ohne Herd gibt es nur einen Platz, also auch keinen anderen Topf im Weg
        _dishes.Section = section;
    }

    // Gibt es mehrere, dann die mit dem kürzesten Weg.
    private Station? FindNearest(StationKind kind, Func<Station, bool>? isAllowed = null)
    {
        var from = _place.Hob?.Placement;
        return _stations
            .Where(s => s.Kind == kind && isAllowed?.Invoke(s) != false)
            .MinBy(s => from is null ? 0 : Math.Pow(s.Placement.X - from.X, 2) + Math.Pow(s.Placement.Z - from.Z, 2));
    }

    private PlannedStep Use(Station station, Func<string> text, StationCommand command, IReadOnlyList<VesselState>? after = null, TimeSpan heatUp = default,
        TakenAmount? takes = null, ContainerMove? container = null) =>
        _dishes.Add(new UseStation(_dishes.Section, text, station.Id, command) { After = after ?? [], HeatUp = heatUp, Takes = takes, Container = container });
    private void Ask(Func<string> text) => _dishes.Add(new AskPerson(_dishes.Section, text));

    // Jemand gibt etwas von Hand in den Topf.
    private void AskFor(Guid? productId, Func<string> text)
    {
        StepAside();
        _dishes.Add(new AskPerson(_dishes.Section, text) { After = productId is { } id ? PotGets(id) : [] });
    }

    // Wie Recipe.IngredientsFor: erst multiplizieren, dann teilen. Zeiten und Temperaturen bleiben gleich.
    private decimal Scale(decimal amount) => amount * _item.Servings / _recipe.Servings;

    private string Describe(MachineStep step) => Describe(step.ProductId!.Value, step.Amount!.Value, step.Unit!.Value);
    private string Describe(Guid productId, decimal amount, MeasuringUnit unit) =>
        $"{Scale(amount):0.###} {unit.ToLabel()} {RecipeMappings.NameOf(productId, _products)}";

    // 45 → "45 s", 600 → "10 min", 90 → "1:30 min"
    private static string FormatTime(int seconds) =>
        seconds < 60 ? $"{seconds} s" : seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60}:{seconds % 60:00} min";
}
