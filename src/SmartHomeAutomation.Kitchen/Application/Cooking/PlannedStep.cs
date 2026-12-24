using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Ein Arbeitsschritt der Küche. Feiner als ein Rezeptschritt: Aus "Wasser und Salz in den Topf" wird
// Topf zum Wasser, Wasser dosieren, Topf zum Salz, Salz dosieren.
internal abstract record PlannedStep(string RecipeName, string Text);

internal sealed record UseStation(string RecipeName, string Text, Guid StationId, StationCommand Command) : PlannedStep(RecipeName, Text);

internal sealed record WaitTime(string RecipeName, string Text, TimeSpan Duration) : PlannedStep(RecipeName, Text);

// Kann keine Station. Die Küche wartet, bis jemand bestätigt.
internal sealed record AskPerson(string RecipeName, string Text) : PlannedStep(RecipeName, Text);
