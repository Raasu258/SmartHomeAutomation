using System.Text.RegularExpressions;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Macht aus einem Rezept für Menschen einen ersten Vorschlag für ein Maschinenrezept, damit niemand leer anfängt.
//
// Es bleibt ein Vorschlag: Gespeichert wird nichts, und was im Text nicht steht (z. B. "Sauce erhitzen", aber wie heiß?),
// bleibt leer. Die Entity nimmt leere Pflichtfelder nicht an, also muss sie jemand ausfüllen.
//
// Erkannt wird über Stichwörter, deutsch und englisch, weil Rezepte aus dem Internet beides sein können.
internal static partial class MachineRecipeDraft
{
    // Erwartet ein Recipe mit Ingredients und CookingSteps (inkl. UsedIngredients).
    public static IReadOnlyList<MachineStepInput> Create(Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products) =>
        recipe.CookingSteps.OrderBy(s => s.Order).SelectMany(step => Translate(step, recipe, products)).ToList();

    private static IEnumerable<MachineStepInput> Translate(CookingStep step, Recipe recipe, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        // Der Name sagt meist, worum es geht. Die Beschreibung nur, wenn er nichts verrät.
        var action = Recognize(step.Name, step) ?? Recognize(step.Description ?? "", step);

        // "Nudeln kochen und abgießen" sind zwei Schritte. Steht sonst nichts da, kommt das Abgießen zuerst: "Abgießen und Sauce zugeben".
        var hasToDrain = PourOff().IsMatch($"{step.Name} {step.Description}");
        var drain = new MachineStepInput(MachineStepKind.Drain, step.Order);
        if (hasToDrain && action is null)
            yield return drain;

        // Dann alles in den Topf. In der Reihenfolge der Zutatenliste, denn die Schritte selbst merken sich keine.
        foreach (var ingredient in recipe.Ingredients)
        {
            if (step.UsedIngredients.FirstOrDefault(u => u.IngredientId == ingredient.Id) is not { } used)
                continue;
            var isDosable = !ingredient.Unit.IsEstimate()
                            && products.GetValueOrDefault(ingredient.ProductId)?.Food?.Dosing is not (null or DosingKind.NotDosable);
            yield return new MachineStepInput(isDosable ? MachineStepKind.Dose : MachineStepKind.Manual,
                step.Order, ProductId: ingredient.ProductId, Amount: used.Amount, Unit: ingredient.Unit);
        }

        if (action is not null)
        {
            yield return action;
            if (hasToDrain)
                yield return drain;
        }
        else if (!hasToDrain && (step.UsedIngredients.Count == 0 || step.Duration > TimeSpan.Zero))
            yield return new MachineStepInput(MachineStepKind.Manual, step.Order, Shorten(step.Description is null ? step.Name : $"{step.Name}: {step.Description}"));
    }

    private static MachineStepInput? Recognize(string text, CookingStep step)
    {
        var seconds = (int)step.Duration.TotalSeconds;
        if (OvenOrPan().IsMatch(text))
            return null;   // kann keine Station

        int? temperature = Degrees().Match(text) is { Success: true } degrees ? int.Parse(degrees.Groups[1].Value) : null;
        if (BringToBoil().IsMatch(text))
            return Heat(temperature ?? 100, 0);   // die Zeit im Rezept ist hier das Aufheizen, und das misst der Herd selbst
        if (Simmer().IsMatch(text))
            return Heat(temperature ?? 95, seconds);
        if (Boil().IsMatch(text))
            return Heat(temperature ?? 100, seconds);
        if (Warm().IsMatch(text) || temperature is not null)
            return Heat(temperature, seconds);
        if (Mix().IsMatch(text))
            return new MachineStepInput(MachineStepKind.Mix, step.Order, Seconds: seconds);
        if (Rest().IsMatch(text))
            return new MachineStepInput(MachineStepKind.Wait, step.Order, Seconds: seconds);
        return null;

        MachineStepInput Heat(int? target, int hold) =>
            new(MachineStepKind.Heat, step.Order, TargetTemperature: target, Seconds: hold);
    }

    private static string Shorten(string text) =>
        text.Length <= MachineStep.MaxInstructionLength ? text : text[..(MachineStep.MaxInstructionLength - 1)] + "…";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\b(\d{2,3})\s*(°|grad\b|degrees\b)", Options)] private static partial Regex Degrees();
    [GeneratedRegex(@"\b(\w*backen|\w*ofen|\w*braten|bake|oven|fry|roast)\b", Options)] private static partial Regex OvenOrPan();
    [GeneratedRegex(@"\b(auf\w*kochen|(bring|come)\b.*\bboil)\b", Options)] private static partial Regex BringToBoil();
    [GeneratedRegex(@"\b(\w*köcheln|simmer)\b", Options)] private static partial Regex Simmer();
    [GeneratedRegex(@"\b(\w*kochen|boil|cook)\b", Options)] private static partial Regex Boil();
    [GeneratedRegex(@"\b(\w*hitzen|\w*wärmen|\w*schmelzen|heat|warm|melt)\b", Options)] private static partial Regex Warm();
    [GeneratedRegex(@"\b(\w*rühren|\w*mischen|stir|mix)\b", Options)] private static partial Regex Mix();
    [GeneratedRegex(@"\b(ab(zu)?gie(ß|ss)en|ab(zu)?schütten|abtropfen|drain)\b", Options)] private static partial Regex PourOff();
    [GeneratedRegex(@"\b(\w*quellen|\w*ruhen|\w*ziehen|\w*warten|rest|soak|wait)\b", Options)] private static partial Regex Rest();
}
