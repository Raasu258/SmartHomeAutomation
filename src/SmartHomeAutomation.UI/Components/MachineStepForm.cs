using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.UI.Components;

// Ein Maschinenschritt zum Bearbeiten: veränderbar, im Gegensatz zu den Records aus den Contracts.
public sealed class MachineStepForm
{
    public MachineStepKind Kind { get; set; } = MachineStepKind.Dose;
    public int? RecipeStep { get; set; }
    public string? Instruction { get; set; }
    public Guid? ProductId { get; set; }
    public decimal? Amount { get; set; }
    public MeasuringUnit? Unit { get; set; }
    public int? TargetTemperature { get; set; }
    public int Minutes { get; set; }
    public int RestSeconds { get; set; }
    public int? Power { get; set; }

    public static MachineStepForm From(MachineStepInput step) => new()
    {
        Kind = step.Kind,
        RecipeStep = step.RecipeStep,
        Instruction = step.Instruction,
        ProductId = step.ProductId,
        Amount = step.Amount,
        Unit = step.Unit,
        TargetTemperature = step.TargetTemperature,
        Minutes = step.Seconds / 60,
        RestSeconds = step.Seconds % 60,
        Power = step.Power
    };

    public static MachineStepForm From(MachineStepDto step) => From(new MachineStepInput(
        step.Kind, step.RecipeStep, step.Instruction, step.ProductId, step.Amount, step.Unit, step.TargetTemperature, step.Seconds, step.Power));

    // Schickt nur mit, was es bei dieser Art gibt. Wer erst "Erhitzen" ausfüllt und dann auf "Warten" wechselt,
    // bekäme sonst einen Fehler über eine Temperatur, die er gar nicht mehr sieht.
    public MachineStepInput ToInput()
    {
        var hasProduct = Kind is MachineStepKind.Dose or MachineStepKind.Manual && ProductId is not null;
        var hasTime = Kind is MachineStepKind.Heat or MachineStepKind.Mix or MachineStepKind.Wait;
        return new MachineStepInput(
            Kind,
            RecipeStep,
            Instruction,
            hasProduct ? ProductId : null,
            hasProduct ? Amount : null,
            hasProduct ? Unit : null,
            Kind == MachineStepKind.Heat ? TargetTemperature : null,
            hasTime ? Minutes * 60 + RestSeconds : 0,
            Kind is MachineStepKind.Heat or MachineStepKind.Mix ? Power : null);
    }
}
