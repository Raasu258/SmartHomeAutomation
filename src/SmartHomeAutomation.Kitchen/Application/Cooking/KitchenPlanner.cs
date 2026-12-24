using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Übersetzt die Rezepte eines Jobs in Arbeitsschritte für die Küche, die gerade aufgebaut ist.
//
// Was keine Station kann, macht ein Mensch (AskPerson). So funktioniert die Steuerung mit einer einzigen Station genauso
// wie mit einer vollen Küche, und jede neue Station nimmt einem ein Stück Handarbeit ab.
//
// Reine Rechnung ohne Datenbank und MQTT, deshalb gut zu testen.
internal static class KitchenPlanner
{
    // Erwartet einen Job mit Items, Recipe, Ingredients und CookingSteps (inkl. UsedIngredients).
    public static IReadOnlyList<PlannedStep> Plan(Job job, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var steps = new List<PlannedStep>();
        foreach (var item in job.Items.OrderBy(i => i.Recipe.Name))
        {
            // Es gibt nur einen Topf. Vor dem nächsten Rezept muss ihn jemand leeren.
            if (steps.LastOrDefault() is { } last)
                steps.Add(new AskPerson(last.RecipeName, $"'{last.RecipeName}' ist fertig. Topf entnehmen."));

            steps.AddRange(new RecipePlan(item, stations, products).Build());
        }
        return steps;
    }

    // Was vor dem Start noch im Weg ist. Lieber vorher alles auf einmal nennen als mitten im Kochen stehen bleiben.
    public static IReadOnlyList<string> FindProblems(
        IReadOnlyList<PlannedStep> plan, IReadOnlyList<Station> stations, Func<Guid, StationState?> getState)
    {
        if (plan.Count == 0)
            return ["Der Job hat keine Rezepte."];

        var problems = new List<string>();
        foreach (var work in plan.OfType<UseStation>().GroupBy(s => s.StationId))
        {
            var station = stations.First(s => s.Id == work.Key);
            var needed = work.Where(s => s.Command.Action == StationAction.Dose).Sum(s => s.Command.Amount ?? 0);

            if (getState(station.Id) is not { } state)
                problems.Add($"'{station.Name}' meldet sich nicht.");
            else if (state.Error is not null)
                problems.Add($"'{station.Name}' hat eine Störung: {state.Error}");
            else if (state.Level < needed)
                problems.Add($"'{station.Name}' reicht nicht: {state.Level:0.###} von {needed:0.###} da. Auffüllen.");
        }
        return problems;
    }

    // Plant ein Rezept. Eigene Klasse, weil sich die Methoden merken müssen, wo der Topf steht.
    private sealed class RecipePlan(JobItem item, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        private readonly Recipe _recipe = item.Recipe;
        private readonly Station? _transporter = stations.FirstOrDefault(s => s.Kind == StationKind.Transporter);
        private readonly List<PlannedStep> _steps = [];
        private Guid? _potAt;

        public IReadOnlyList<PlannedStep> Build()
        {
            if (_transporter is not null)
                Use(_transporter, "Leeren Topf holen", StationCommand.New(StationAction.TakePot));

            AskForForgottenIngredients();
            foreach (var step in _recipe.CookingSteps.OrderBy(s => s.Order))
                Add(step);

            if (Find(StationKind.Serving) is { } serving)
                BringPotTo(serving);
            return _steps;
        }

        private void Add(CookingStep step)
        {
            // Zutaten kommen immer zuerst in den Topf, auch wenn sie an einem Heiz- oder Rührschritt hängen.
            // Sortiert, weil die Datenbank keine Reihenfolge verspricht: Derselbe Job soll immer denselben Plan ergeben.
            var byHand = step.UsedIngredients.OrderBy(used => used.IngredientId).Where(used => !TryDose(used)).Select(Describe).ToList();

            if (step.Kind == CookingStepKind.Manual)
            {
                var ingredients = byHand.Count > 0 ? $" ({string.Join(", ", byHand)})" : "";
                Ask($"{step.Name}{ingredients}{(step.Description is null ? "" : $". {step.Description}")}");
                return;
            }
            if (byHand.Count > 0)
                Ask($"Von Hand zugeben: {string.Join(", ", byHand)}");

            var seconds = (int)step.Duration.TotalSeconds;
            var minutes = $"{step.Duration.TotalMinutes:0.#} min";
            switch (step.Kind)
            {
                case CookingStepKind.Heat when Find(StationKind.Hob) is { } hob && step.TargetTemperature is { } target:
                    BringPotTo(hob);
                    Use(hob, $"{step.Name}: {target} °C, {minutes}",
                        StationCommand.New(StationAction.Heat, targetTemperature: target, seconds: seconds));
                    break;
                case CookingStepKind.Heat:
                    Ask($"{step.Name}: {(step.TargetTemperature is { } degrees ? $"{degrees} °C, " : "")}{minutes}");
                    break;

                case CookingStepKind.Mix when Find(StationKind.Mixer) is { } mixer:
                    BringPotTo(mixer);
                    Use(mixer, $"{step.Name}: {minutes}", StationCommand.New(StationAction.Mix, seconds: seconds));
                    break;
                case CookingStepKind.Mix:
                    Ask($"{step.Name}: {minutes} rühren");
                    break;

                case CookingStepKind.Wait when step.Duration > TimeSpan.Zero:
                    _steps.Add(new WaitTime(_recipe.Name, $"{step.Name}: {minutes}", step.Duration));
                    break;

                // Dose ist oben schon erledigt. Transport braucht keinen eigenen Befehl: BringPotTo bewegt den Topf,
                // sobald ihn eine andere Station braucht.
            }
        }

        private bool TryDose(StepIngredient used)
        {
            var ingredient = _recipe.Ingredients.First(i => i.Id == used.IngredientId);
            var doser = stations.FirstOrDefault(s => s.Kind == StationKind.Doser && s.ProductId == ingredient.ProductId);

            // Umrechnen kann scheitern: 1 EL Mehl lässt sich nicht in Gramm sagen, eine Prise in gar nichts.
            if (doser is null || products.GetValueOrDefault(ingredient.ProductId) is not { } product
                || !MeasuringUnitConversion.TryConvert(Scale(used.Amount), ingredient.Unit, product.DefaultUnit, out var amount))
                return false;

            amount = decimal.Round(amount, Quantity.Scale);
            if (amount <= 0)
                return false;

            BringPotTo(doser);
            Use(doser, $"{amount:0.###} {product.DefaultUnit.ToLabel()} {product.Name} dosieren",
                StationCommand.New(StationAction.Dose, amount: amount));
            return true;
        }

        // Kein Schritt erwähnt sie (ganz). Lieber am Anfang daran erinnern als weglassen.
        private void AskForForgottenIngredients()
        {
            var forgotten = _recipe.Ingredients
                .Select(i => (Ingredient: i, Left: i.Amount - _recipe.CookingSteps.SelectMany(s => s.UsedIngredients)
                    .Where(u => u.IngredientId == i.Id).Sum(u => u.Amount)))
                .Where(x => x.Left > 0)
                .Select(x => Describe(x.Ingredient, x.Left))
                .ToList();
            if (forgotten.Count > 0)
                Ask($"Bereitlegen, kein Schritt gibt es zu: {string.Join(", ", forgotten)}");
        }

        private void BringPotTo(Station station)
        {
            if (_potAt == station.Id)
                return;

            var text = $"Topf zu '{station.Name}'";
            if (_transporter is null)
                Ask($"{text} stellen");
            else
                Use(_transporter, text, StationCommand.New(StationAction.MovePot, targetStationId: station.Id));
            _potAt = station.Id;
        }

        private Station? Find(StationKind kind) => stations.FirstOrDefault(s => s.Kind == kind);
        private void Use(Station station, string text, StationCommand command) => _steps.Add(new UseStation(_recipe.Name, text, station.Id, command));
        private void Ask(string text) => _steps.Add(new AskPerson(_recipe.Name, text));

        // Wie Recipe.IngredientsFor: erst multiplizieren, dann teilen.
        private decimal Scale(decimal amount) => amount * item.Servings / _recipe.Servings;

        private string Describe(StepIngredient used) => Describe(_recipe.Ingredients.First(i => i.Id == used.IngredientId), used.Amount);
        private string Describe(Ingredient ingredient, decimal amount) =>
            $"{Scale(amount):0.###} {ingredient.Unit.ToLabel()} {products.GetValueOrDefault(ingredient.ProductId)?.Name ?? RecipeMappings.UnknownProductName}";
    }
}
