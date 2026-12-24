using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Zu welchem Rezept und welchem seiner Schritte etwas gehört. Step null = gehört zu keinem ("Topf holen").
internal sealed record PlanSection(string Recipe, string? Step = null);

// Ein Arbeitsschritt der Küche. Feiner als ein Maschinenschritt: Aus "5 g Salz dosieren" wird
// Topf zum Salz, Salz dosieren.
internal abstract record PlannedStep(PlanSection Section, string Text)
{
    public RunStepDto ToDto() => new(Section.Recipe, Text, (this as UseStation)?.StationId, Section.Step, this is AskPerson);
}

internal sealed record UseStation(PlanSection Section, string Text, Guid StationId, StationCommand Command) : PlannedStep(Section, Text);

internal sealed record WaitTime(PlanSection Section, string Text, TimeSpan Duration) : PlannedStep(Section, Text);

// Kann keine Station. Die Küche wartet, bis jemand bestätigt.
internal sealed record AskPerson(PlanSection Section, string Text) : PlannedStep(Section, Text);
