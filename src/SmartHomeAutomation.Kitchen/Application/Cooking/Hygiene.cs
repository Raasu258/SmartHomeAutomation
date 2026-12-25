using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Wann ein Topf oder eine Dose ohne Spülen noch einmal benutzt werden darf. Alle Regeln stehen nur hier.
//
//   Water    für alles
//   Plant    nur, wenn das Nächste alles enthält, was schon darin war. So kommt nichts Fremdes dazu, auch kein Allergen
//   Residue  nie
//   Raw      nie, und ohne Spülmaschine darf es auch nicht ungespült zurück in den Schrank
//
// Und immer nur bis MaxAge. Danach hilft auch Aufkochen nicht: Manche Keime hinterlassen Gifte, die das überstehen.
//
// Vernünftige Startwerte, keine geprüften Vorschriften.
internal static class Hygiene
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(2);

    // Im Zweifel die strengere Stufe: Ob Fleisch schon gegart ist, steht nirgends.
    public static SoilLevel SoilOf(ProductDto? product) => product switch
    {
        { IsAlwaysAvailable: true } => SoilLevel.Water,   // kommt aus der Leitung
        { Food.Category: FoodCategory.Meat or FoodCategory.Fish } => SoilLevel.Raw,
        { Food.Diet: DietType.Omnivore or DietType.Pescetarian } => SoilLevel.Raw,
        { Food: { Dosing: not DosingKind.Granular } food } when food.Allergens.Contains(Allergen.Eggs) => SoilLevel.Raw,
        { Food: { Diet: DietType.Vegan, Dosing: DosingKind.Granular } } => SoilLevel.Plant,
        _ => SoilLevel.Residue
    };

    public static bool CanReuse(VesselState vessel, IReadOnlyCollection<Guid> next, DateTime now) =>
        vessel.IsClean || now - vessel.UsedAt < MaxAge && vessel.Soil switch
        {
            SoilLevel.Water => true,
            SoilLevel.Plant => vessel.Contents.All(next.Contains),
            _ => false
        };
}
