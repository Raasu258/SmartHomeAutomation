using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Verteilt die Maschinenrezepte eines Jobs auf die Küche, die gerade aufgebaut ist. Das Ergebnis ist die Checkliste, die der
// KitchenRunner Punkt für Punkt abarbeitet und die 3D-Ansicht und die Job-Seite anzeigen.
//
// Was keine Station kann, macht ein Mensch (AskPerson), ohne Maschinenrezept also alles. So funktioniert die Steuerung mit
// einer einzigen Station genauso wie mit einer vollen Küche, und jede neue Station nimmt einem ein Stück Handarbeit ab.
//
// Reine Rechnung ohne Datenbank und MQTT, deshalb gut zu testen.
internal static class KitchenPlanner
{
    // Erwartet einen Job mit Items und Recipe, alles darin geladen (siehe RunPreparation).
    public static IReadOnlyList<PlannedStep> Plan(Job job, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var steps = new List<PlannedStep>();
        foreach (var item in job.Items.OrderBy(i => i.Recipe.Name))
        {
            // Es gibt nur einen Topf. Vor dem nächsten Rezept muss ihn jemand leeren.
            if (steps.LastOrDefault() is { } last)
                steps.Add(new AskPerson(new PlanSection(last.Section.Recipe), () => T($"'{last.Section.Recipe}' ist fertig. Topf entnehmen.")));

            steps.AddRange(new RecipePlan(item, stations, products).Build());
        }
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
            var needed = work.Sum(s => s.Command.Action switch
            {
                StationAction.Dose => s.Command.Amount ?? 0,
                StationAction.TakePot => 1,
                _ => 0
            });
            // Mehr Rezepte als Töpfe: Ein voller Schrank genügt für den Anfang. Ist er leer, hält die Küche an, bis gespült ist.
            if (station.Kind == StationKind.PotStorage)
                needed = Math.Min(needed, station.CountPlaces(isFrozen: false)!.Value);

            if (getState(station.Id) is not { } state)
                problems.Add(stations.FirstOrDefault(s => s.Id == station.ControllerId) is { } controller
                    ? T($"'{station.Name}' meldet sich nicht. Läuft die Steuerung '{controller.Name}'?")
                    : T($"'{station.Name}' meldet sich nicht."));
            else if (state.Error is not null)
                problems.Add(T($"'{station.Name}' hat eine Störung: {T(state.Error)}"));
            else if (state.Pressure <= 0)
                problems.Add(T($"'{station.Name}' hat keinen Wasserdruck. Ist der Absperrhahn auf?"));
            else if (state.Level < needed)
                problems.Add(T($"'{station.Name}' reicht nicht: {state.Level:0.###} von {needed:0.###} da. Auffüllen."));

            problems.AddRange(FindMissingContents(station, work, products));
        }
        problems.AddRange(FindUnconnected(plan, stations));
        problems.AddRange(FindTooHeavy(plan, stations, products));
        return problems;
    }

    // Was in den Schränken liegt, weiß die Steuerung selbst, nicht das Gerät.
    private static IEnumerable<string> FindMissingContents(
        Station storage, IEnumerable<UseStation> work, IReadOnlyDictionary<Guid, ProductDto> products) =>
        from step in work
        where step.Command.Action == StationAction.Fetch
        group step.Command.Amount!.Value by step.Command.ProductId!.Value into fetched
        let needed = fetched.Sum()
        let there = storage.AmountOf(fetched.Key)
        where there < needed
        select T($"In '{storage.Name}' fehlt {RecipeMappings.NameOf(fetched.Key, products)}: {there:0.###} von {needed:0.###} da.");

    // Zu weit weg vom Band, oder zu hoch und kein Aufzug daneben.
    private static IEnumerable<string> FindUnconnected(IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations)
    {
        var used = plan.OfType<UseStation>().SelectMany(s => new[] { s.StationId, s.Command.TargetStationId }).ToHashSet();
        var belt = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);
        foreach (var station in stations.Where(s => used.Contains(s.Id)))
        {
            if (stations.FindAccess(station)?.Kind == BeltAccessKind.TooFar)
                yield return T($"'{belt!.Name}' kommt nicht bis '{station.Name}'. Höchstens {BeltTrack.Reach} m neben das Band stellen.");
            else if (stations.FindAccess(station)?.Kind == BeltAccessKind.NeedsLift)
                yield return T($"'{station.Name}' ist nicht auf Höhe von '{belt!.Name}'. Einen Aufzug ans Band stellen, direkt neben '{station.Name}'.");
        }
    }

    // Rechnet mit, wie der Topf immer schwerer wird. Was ein Mensch von Hand zugibt, ist nicht dabei.
    private static IEnumerable<string> FindTooHeavy(
        IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var heaviest = new Dictionary<Guid, double>();   // Station mit Motor → Gramm
        var (pot, box) = (Weight.Pot, Weight.Box);
        foreach (var (stationId, command) in plan.OfType<UseStation>().Select(s => (s.StationId, s.Command)))
        {
            switch (command.Action)
            {
                case StationAction.TakePot:
                    pot = Weight.Pot;
                    break;
                case StationAction.Dose:
                    pot += GramsOf(command, stations.First(s => s.Id == stationId).ProductId);
                    break;
                case StationAction.Fetch:
                    box = Weight.Box + GramsOf(command, command.ProductId);
                    break;
                case StationAction.Carry:
                    Lifts(stationId, stations.Any(s => s.Id == command.FromStationId && s.Kind == StationKind.PotStorage) ? pot : box);
                    break;
                case StationAction.EmptyBox:
                    Lifts(stationId, box);
                    pot += box - Weight.Box;
                    box = Weight.Box;
                    break;
                case StationAction.MovePot:
                    Lifts(stationId, pot);
                    break;
            }
        }

        return
            from station in stations
            where heaviest.ContainsKey(station.Id) && heaviest[station.Id] / 1000 > station.MaxLoadKg
            select T($"Der Motor von '{station.Name}' ist zu schwach: Er bewegt höchstens {station.MaxLoadKg:0.0} kg, hier werden es {heaviest[station.Id] / 1000:0.0} kg.");

        void Lifts(Guid id, double grams) => heaviest[id] = Math.Max(heaviest.GetValueOrDefault(id), grams);

        double GramsOf(StationCommand command, Guid? productId) =>
            (double)command.Amount!.Value * Weight.GramsPer(products.GetValueOrDefault(productId!.Value)?.DefaultUnit);
    }

    // Plant ein Rezept. Eigene Klasse, weil sich die Methoden merken müssen, wo der Topf steht.
    private sealed class RecipePlan(JobItem item, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        private readonly Recipe _recipe = item.Recipe;
        private readonly Station? _transporter = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);
        private readonly List<PlannedStep> _steps = [];
        private PlanSection _section = new(item.Recipe.Name);
        private Guid? _potAt;

        public IReadOnlyList<PlannedStep> Build()
        {
            if (_recipe.MachineRecipe is { } machine)
                AddMachineSteps(machine);
            else
                AddStepsByHand();
            return _steps;
        }

        private void AddMachineSteps(MachineRecipe machine)
        {
            TakePot();

            var unused = machine.FindUnused(_recipe).ToList();
            if (unused.Count > 0)
                Remind(() => unused.Select(rest => Describe(rest.ProductId, rest.Amount, rest.Unit)));

            foreach (var step in machine.Steps.OrderBy(s => s.Order))
            {
                _section = new PlanSection(_recipe.Name, _recipe.CookingSteps.FirstOrDefault(s => s.Order == step.RecipeStep)?.Name);
                Add(step);
            }

            _section = new PlanSection(_recipe.Name);
            if (Find(StationKind.Serving) is { } serving)
                BringPotTo(serving);
        }

        // Aus dem Topfschrank, falls es einen gibt. Sonst hat jemand einen Topf an den Anfang des Bands gestellt.
        private void TakePot()
        {
            if (_transporter is null)
                return;
            if (Find(StationKind.PotStorage) is not { } storage)
            {
                Use(_transporter, () => T("Leeren Topf holen"), StationCommand.New(StationAction.TakePot));
                return;
            }

            Use(storage, () => T($"Leeren Topf aus '{storage.Name}' holen"), StationCommand.New(StationAction.TakePot));
            if (FindLift(storage) is { } lift)
                Carry(lift, () => T($"'{lift.Name}' bringt den Topf zum Band"), from: storage, to: _transporter);
        }

        // Neue Art von Schritt = neuer Fall hier: Welche Station macht das, und was steht in der Checkliste?
        private void Add(MachineStep step)
        {
            // Zusätze am Ende der Zeile. Funktionen, weil sie erst beim Anzeigen übersetzt werden (siehe PlannedStep).
            string Note() => step.Instruction is null ? "" : $". {step.Instruction}";
            string Power() => step.Power is { } percent ? T($", {percent} % Leistung") : "";
            string Hold() => step.Seconds > 0 ? T($", {FormatTime(step.Seconds)} halten") : "";

            switch (step.Kind)
            {
                case MachineStepKind.Dose:
                    if (!TryDose(step, Note))
                        Ask(() => T($"Von Hand zugeben: {Describe(step)}") + Note());
                    break;

                case MachineStepKind.Heat:
                    UseOrAsk(StationKind.Hob, () => T($"Auf {step.TargetTemperature} °C erhitzen") + Hold() + Power() + Note(),
                        StationCommand.New(StationAction.Heat, targetTemperature: step.TargetTemperature, seconds: step.Seconds, power: step.Power));
                    break;

                case MachineStepKind.Mix:
                    UseOrAsk(StationKind.Mixer, () => T($"{FormatTime(step.Seconds)} rühren") + Power() + Note(),
                        StationCommand.New(StationAction.Mix, seconds: step.Seconds, power: step.Power));
                    break;

                case MachineStepKind.Wait:
                    _steps.Add(new WaitTime(_section, () => T($"{FormatTime(step.Seconds)} warten") + Note(), TimeSpan.FromSeconds(step.Seconds)));
                    break;

                case MachineStepKind.Manual:
                    Ask(() => step.ProductId is null ? step.Instruction!
                        : step.Instruction is null ? T($"Von Hand zugeben: {Describe(step)}")
                        : $"{step.Instruction}: {Describe(step)}");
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
                _section = new PlanSection(_recipe.Name, step.Name);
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
            return $"{step.Name}{(details == "" ? "" : $" ({details})")}{(step.Description is null ? "" : $". {step.Description}")}";
        }

        // Kein Schritt erwähnt diese Zutaten (ganz). Lieber am Anfang daran erinnern als weglassen.
        private void Remind(Func<IEnumerable<string>> ingredients) =>
            Ask(() => T($"Bereitlegen, kein Schritt gibt es zu: {string.Join(", ", ingredients())}"));

        private bool TryDose(MachineStep step, Func<string> note)
        {
            // Umrechnen kann scheitern: 1 EL Mehl lässt sich nicht in Gramm sagen.
            if (products.GetValueOrDefault(step.ProductId!.Value) is not { } product
                || !MeasuringUnitConversion.TryConvert(Scale(step.Amount!.Value), step.Unit!.Value, product.DefaultUnit, out var amount))
                return false;

            amount = decimal.Round(amount, Quantity.Scale);
            if (amount <= 0)
                return false;

            var doser = stations.FirstOrDefault(s => s.Kind.Doses() && s.ProductId == product.Id);
            if (doser is null)
                return TryFetch(product, amount, note);

            BringPotTo(doser);
            Use(doser, () => T($"{amount:0.###} {product.DefaultUnit.ToLabel()} {product.Name} dosieren") + note(),
                StationCommand.New(StationAction.Dose, amount: amount));
            return true;
        }

        // Kein eigener Dosierer, aber in einem Schrank vorhanden: Die Zutat kommt in einer Dose zum Topf. Der bleibt stehen.
        private bool TryFetch(ProductDto product, decimal amount, Func<string> note)
        {
            // Eine ganze Zwiebel in den Topf zu kippen hilft niemandem, die muss erst jemand schneiden.
            if (product.Food?.Dosing is null or DosingKind.NotDosable)
                return false;

            // Liegt sie in mehreren, dann aus dem mit dem größten Vorrat.
            var storage = stations.Where(s => s.AmountOf(product.Id) > 0).MaxBy(s => s.AmountOf(product.Id));
            if (_transporter is null || storage is null)
                return false;

            if (_potAt is null)
            {
                if ((Find(StationKind.Hob) ?? Find(StationKind.Mixer) ?? Find(StationKind.Serving)) is not { } place)
                    return false;
                BringPotTo(place);
            }
            Use(storage, () => T($"{amount:0.###} {product.DefaultUnit.ToLabel()} {product.Name} aus '{storage.Name}' holen") + note(),
                StationCommand.New(StationAction.Fetch, amount: amount, productId: product.Id, unit: product.DefaultUnit,
                    isFrozen: storage.IsFrozen(product.Id), slot: storage.SlotOf(product.Id)));

            // Hängt der Schrank höher als das Band, fährt die Dose mit dem Aufzug, voll hinunter und leer wieder hinauf.
            var lift = FindLift(storage);
            if (lift is not null)
                Carry(lift, () => T($"Dose mit {product.Name}: '{lift.Name}' bringt sie zum Band"), from: storage, to: _transporter);
            Use(_transporter, () => T($"Dose mit {product.Name} in den Topf leeren"),
                StationCommand.New(StationAction.EmptyBox, targetStationId: _potAt, fromStationId: (lift ?? storage).Id));
            if (lift is not null)
                Carry(lift, () => T($"Leere Dose zurück in '{storage.Name}'"), from: _transporter, to: storage);
            return true;
        }

        private Station? FindLift(Station storage) =>
            stations.FindAccess(storage)?.LiftId is { } id ? stations.First(s => s.Id == id) : null;

        private void Carry(Station lift, Func<string> text, Station from, Station to) =>
            Use(lift, text, StationCommand.New(StationAction.Carry, fromStationId: from.Id, targetStationId: to.Id));

        private void UseOrAsk(StationKind kind, Func<string> text, StationCommand command)
        {
            if (Find(kind) is not { } station)
            {
                Ask(text);
                return;
            }
            BringPotTo(station);
            Use(station, text, command);
        }

        private void BringPotTo(Station station)
        {
            if (_potAt == station.Id)
                return;

            if (_transporter is null)
                Ask(() => T($"Topf zu '{station.Name}' stellen"));
            else
                Use(_transporter, () => T($"Topf zu '{station.Name}'"), StationCommand.New(StationAction.MovePot, targetStationId: station.Id));
            _potAt = station.Id;
        }

        private Station? Find(StationKind kind) => stations.FirstOrDefault(s => s.Kind == kind);
        private void Use(Station station, Func<string> text, StationCommand command) => _steps.Add(new UseStation(_section, text, station.Id, command));
        private void Ask(Func<string> text) => _steps.Add(new AskPerson(_section, text));

        // Wie Recipe.IngredientsFor: erst multiplizieren, dann teilen. Zeiten und Temperaturen bleiben gleich.
        private decimal Scale(decimal amount) => amount * item.Servings / _recipe.Servings;

        private string Describe(MachineStep step) => Describe(step.ProductId!.Value, step.Amount!.Value, step.Unit!.Value);
        private string Describe(Guid productId, decimal amount, MeasuringUnit unit) =>
            $"{Scale(amount):0.###} {unit.ToLabel()} {RecipeMappings.NameOf(productId, products)}";

        // 45 → "45 s", 600 → "10 min", 90 → "1:30 min"
        private static string FormatTime(int seconds) =>
            seconds < 60 ? $"{seconds} s" : seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60}:{seconds % 60:00} min";
    }
}
