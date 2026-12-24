using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Eine einzelne Handlung. Was die Felder bei welcher Art bedeuten, steht bei MachineStepInput.
// Immer vollständig: Ein Heizschritt ohne Temperatur lässt sich gar nicht erst anlegen. Deshalb muss beim Kochen niemand
// mehr nachsehen, ob etwas fehlt.
internal sealed class MachineStep
{
    public const int MaxInstructionLength = 500;
    public const int MaxSeconds = 24 * 60 * 60;

    // Grenzen in °C. Fangen Tippfehler ab (1000 statt 100), bevor daraus ein Heizbefehl wird.
    public const int MinTemperature = 30;
    public const int MaxTemperature = 250;

    public const int MinPower = 10;   // Prozent. Darunter wird ein Topf nie heiß.

    public Guid Id { get; private set; }
    public Guid MachineRecipeId { get; private set; }
    public int Order { get; private set; }
    public MachineStepKind Kind { get; private set; }

    // Nummer statt Fremdschlüssel: Beim Bearbeiten eines Rezepts werden seine Schritte neu angelegt und bekommen neue Ids.
    public int? RecipeStep { get; private set; }

    public string? Instruction { get; private set; }

    // Das Produkt, nicht die Zutat des Rezepts: aus demselben Grund wie bei RecipeStep.
    public Guid? ProductId { get; private set; }
    public decimal? Amount { get; private set; }
    public MeasuringUnit? Unit { get; private set; }

    public int? TargetTemperature { get; private set; }
    public int Seconds { get; private set; }
    public int? Power { get; private set; }

    private MachineStep() { }  // für EF Core

    internal MachineStep(int order, MachineStepInput input)
    {
        var kind = input.Kind;
        EnumGuard.ThrowIfUndefined(kind);
        if (input.Unit is { } unit)
            EnumGuard.ThrowIfUndefined(unit);
        if (input.Amount is { } amount)
            Quantity.ThrowIfInvalid(amount);

        var instruction = string.IsNullOrWhiteSpace(input.Instruction) ? null : input.Instruction.Trim();
        var isTimed = kind is MachineStepKind.Mix or MachineStepKind.Wait;

        Require(input.RecipeStep is null or > 0, T("Rezeptschritte zählen ab 1."));
        Require(instruction is null || instruction.Length <= MaxInstructionLength, T($"Die Anweisung ist zu lang (höchstens {MaxInstructionLength} Zeichen)."));

        Require(input.ProductId is null || kind is MachineStepKind.Dose or MachineStepKind.Manual, T("Ein Produkt gibt es nur beim Dosieren und bei Handarbeit."));
        Require(input.ProductId is not null || kind != MachineStepKind.Dose, T("Beim Dosieren fehlt das Produkt."));
        Require((input.ProductId is null) == (input.Amount is null) && (input.ProductId is null) == (input.Unit is null), T("Produkt, Menge und Einheit gehören zusammen."));
        Require(kind != MachineStepKind.Dose || !input.Unit!.Value.IsEstimate(), T("Eine Maschine braucht eine genaue Menge, keine Prise."));
        Require(kind != MachineStepKind.Manual || instruction is not null || input.ProductId is not null, T("Es fehlt, was zu tun ist."));

        Require((input.TargetTemperature is not null) == (kind == MachineStepKind.Heat), T("Eine Temperatur braucht es beim Erhitzen, und nur dort."));
        Require(input.TargetTemperature is null or >= MinTemperature and <= MaxTemperature, T($"Die Temperatur muss zwischen {MinTemperature} und {MaxTemperature} °C liegen."));
        Require(input.Seconds is >= 0 and <= MaxSeconds, T("Die Dauer muss zwischen 0 und 24 Stunden liegen."));
        Require(input.Seconds > 0 || !isTimed, T("Es fehlt die Dauer."));
        Require(input.Seconds == 0 || isTimed || kind == MachineStepKind.Heat, T("Eine Dauer gibt es nur beim Erhitzen, Rühren und Warten."));
        Require(input.Power is null || kind is MachineStepKind.Heat or MachineStepKind.Mix, T("Eine Leistung gibt es nur beim Erhitzen und Rühren."));
        Require(input.Power is null or >= MinPower and <= 100, T($"Die Leistung muss zwischen {MinPower} und 100 % liegen."));

        Id = Guid.CreateVersion7();
        Order = order;
        Kind = kind;
        RecipeStep = input.RecipeStep;
        Instruction = instruction;
        ProductId = input.ProductId;
        Amount = input.Amount;
        Unit = input.Unit;
        TargetTemperature = input.TargetTemperature;
        Seconds = input.Seconds;
        Power = input.Power;

        // Mit Nummer, sonst sucht man bei zwanzig Schritten den falschen.
        void Require(bool condition, string message)
        {
            if (!condition)
                throw new ArgumentException(T($"Maschinenschritt {order}: {message}"));
        }
    }
}
