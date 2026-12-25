using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Zu welchem Rezept und welchem seiner Schritte etwas gehört. Ohne Schritt = gehört zu keinem ("Topf holen"), ohne Rezept =
// Aufräumen. Merkt sich das Rezept statt seines Namens, damit jeder Zuschauer die Überschrift in seiner Sprache bekommt.
// HobId: Jeder Topf hat für sein ganzes Rezept einen festen Herd. Leer = die Küche kocht immer nur in einem Topf.
internal sealed record PlanSection(Recipe? Recipe = null, CookingStep? CookingStep = null, Guid HobId = default)
{
    public string RecipeName => Recipe?.DisplayName ?? "";
    public string? Step => Recipe?.Translate(CookingStep?.Name);
}

// Ein Arbeitsschritt der Küche. Feiner als ein Maschinenschritt: Aus "5 g Salz dosieren" wird
// Topf zum Herd, Salz dosieren.
//
// Der Text ist eine Funktion: Jeder, der gerade zuschaut, bekommt ihn in seiner Sprache, egal wer den Job gestartet hat.
internal abstract record PlannedStep(PlanSection Section, Func<string> GetText)
{
    public string Text => GetText();

    // Stand der Töpfe und Dosen, die dieser Schritt verändert hat. Gilt, sobald er geschafft ist (siehe DishPlan).
    public IReadOnlyList<VesselState> After { get; init; } = [];

    // Was dieser Schritt für sich allein braucht: Herd, Stationen, Topf, Dose. Trägt DishPlan.Add ein.
    public IReadOnlySet<Guid> Needs { get; init; } = new HashSet<Guid>();

    // Grob, wie lange es dauert. Nur für die Timeline.
    public abstract TimeSpan Estimate { get; }

    // Die eine Regel, nach der mehrere Töpfe gleichzeitig kochen: Ein Schritt darf anfangen, sobald alles geschafft ist, was
    // vor ihm in der Liste steht und etwas davon auch braucht. Alles andere stört ihn nicht und läuft nebenher.
    public bool MustWaitFor(PlannedStep earlier) => Needs.Overlaps(earlier.Needs);

    public RunStepDto ToDto(RunStepState state = RunStepState.Open) =>
        new(Section.RecipeName, Text, (this as UseStation)?.StationId, Section.Step, this is AskPerson, state);
}

internal sealed record UseStation(PlanSection Section, Func<string> GetText, Guid StationId, StationCommand Command) : PlannedStep(Section, GetText)
{
    // Nimmt etwas aus einem Schrank, dem Gewürzkarussell oder einer Flasche. Danach ist dort weniger (Station.Contents).
    public bool TakesFromContents => Command is { Action: StationAction.Fetch or StationAction.Dose, ProductId: not null };

    // Nur beim Heizen: Bis dahin dauert es, bis alles heiß ist. Danach zählt erst die Haltezeit.
    public TimeSpan HeatUp { get; init; }

    public override TimeSpan Estimate => HeatUp + TimeSpan.FromSeconds(Command.Action switch
    {
        StationAction.Heat or StationAction.Mix => Command.Seconds ?? 0,
        StationAction.Wash => DishRack.WashSeconds + DishRack.DrySeconds,
        StationAction.Fetch => 40,   // Dose holen, Behälter holen, füllen, zurückstellen
        _ => 15
    });
}

internal sealed record WaitTime(PlanSection Section, Func<string> GetText, TimeSpan Duration) : PlannedStep(Section, GetText)
{
    public override TimeSpan Estimate => Duration;
}

// Kann keine Station. Die Küche wartet, bis jemand bestätigt.
internal sealed record AskPerson(PlanSection Section, Func<string> GetText) : PlannedStep(Section, GetText)
{
    // Hat der Mensch etwas weggenommen, merkt das Band es nicht von selbst. Dann bekommt es diese Nachricht.
    public (Guid StationId, StationCommand Command)? Tell { get; init; }

    public override TimeSpan Estimate => TimeSpan.FromMinutes(1);
}
