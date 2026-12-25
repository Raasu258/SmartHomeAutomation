using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Zu welchem Rezept und welchem seiner Schritte etwas gehört. Step null = gehört zu keinem ("Topf holen").
internal sealed record PlanSection(string Recipe, string? Step = null);

// Ein Arbeitsschritt der Küche. Feiner als ein Maschinenschritt: Aus "5 g Salz dosieren" wird
// Topf zum Salz, Salz dosieren.
//
// Der Text ist eine Funktion: Jeder, der gerade zuschaut, bekommt ihn in seiner Sprache, egal wer den Job gestartet hat.
internal abstract record PlannedStep(PlanSection Section, Func<string> GetText)
{
    public string Text => GetText();

    // Stand der Töpfe und Dosen, die dieser Schritt verändert hat. Gilt, sobald er geschafft ist (siehe DishPlan).
    public IReadOnlyList<VesselState> After { get; init; } = [];

    public RunStepDto ToDto() => new(Section.Recipe, Text, (this as UseStation)?.StationId, Section.Step, this is AskPerson);
}

internal sealed record UseStation(PlanSection Section, Func<string> GetText, Guid StationId, StationCommand Command) : PlannedStep(Section, GetText);

internal sealed record WaitTime(PlanSection Section, Func<string> GetText, TimeSpan Duration) : PlannedStep(Section, GetText);

// Kann keine Station. Die Küche wartet, bis jemand bestätigt.
internal sealed record AskPerson(PlanSection Section, Func<string> GetText) : PlannedStep(Section, GetText);
