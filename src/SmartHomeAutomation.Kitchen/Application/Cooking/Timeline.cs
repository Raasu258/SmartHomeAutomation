namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Schätzt, wann was in der Küche wieder frei ist. Der KitchenPlanner plant damit immer den Topf weiter, der als Nächstes
// Zeit hat: Während die Nudeln zehn Minuten kochen, kommt die Sauce an die Reihe.
//
// Liegt die Schätzung daneben, wird nichts falsch. Es wartet nur mal etwas länger als nötig (siehe PlannedStep.MustWaitFor).
internal sealed class Timeline
{
    private readonly Dictionary<Guid, TimeSpan> _freeAt = [];   // Herd, Station, Topf oder Dose → ab wann, gerechnet vom Start

    public TimeSpan FreeAt(Guid id) => _freeAt.GetValueOrDefault(id);

    public void Add(PlannedStep step)
    {
        var end = step.Needs.Max(FreeAt) + step.Estimate;
        foreach (var id in step.Needs)
            _freeAt[id] = end;
    }
}
