using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// RecipeRevision: der Stand des Rezepts, den der Nutzer beim Bearbeiten vor sich hatte (RecipeDto.Revision).
// Hat es inzwischen jemand geändert, lehnt der Server ab, statt etwas Ungeprüftes als geprüft zu speichern.
public sealed record SaveMachineRecipeRequest(int RecipeRevision, IReadOnlyList<MachineStepInput> Steps);

// Ein Schritt ist genau eine Handlung. Die Reihenfolge ergibt sich aus der Position in der Liste.
//   RecipeStep:         Nummer des Rezeptschritts, den er umsetzt (1, 2, …). Null = gehört zu keinem.
//   Instruction:        Pflicht bei Manual ohne Produkt, sonst eine Notiz.
//   ProductId, Amount, Unit: Pflicht bei Dose, erlaubt bei Manual ("1 Zwiebel schneiden").
//   TargetTemperature:  in °C, Pflicht bei Heat.
//   Seconds:            Heat = Haltezeit ab Erreichen der Temperatur, Mix und Wait = Dauer.
//   Power:              in Prozent, nur Heat (Heizleistung) und Mix (Drehzahl). Null = volle Leistung.
public sealed record MachineStepInput(
    MachineStepKind Kind,
    int? RecipeStep = null,
    string? Instruction = null,
    Guid? ProductId = null,
    decimal? Amount = null,
    MeasuringUnit? Unit = null,
    int? TargetTemperature = null,
    int Seconds = 0,
    int? Power = null);
