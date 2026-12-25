using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Ein Platz zum Kochen: ein Herd und das Rezept, das gerade darauf geplant wird. Eine Küche mit zwei Herden hat zwei.
// hob null = keiner da, dann macht ein Mensch das Heizen.
internal sealed class CookingPlace(Station? hob)
{
    public Station? Hob => hob;
    public Guid HobId => hob?.Id ?? Guid.Empty;
    public RecipePlan? Recipe { get; set; }
    // So viel früher geht es hier weiter, bevor der Herd frei wird.
    public TimeSpan Lead => Recipe?.Lead ?? TimeSpan.Zero;
    public bool IsFree => Recipe is null or { IsDone: true };
}
