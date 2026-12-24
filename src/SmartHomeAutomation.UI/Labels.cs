using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.UI;

// Deutsche Anzeigetexte. Die API bleibt bei den englischen Enum-Namen.
public static class Labels
{
    public static string ToLabel(this MeasuringUnit unit) => unit switch
    {
        MeasuringUnit.Gram => "g",
        MeasuringUnit.Kilogram => "kg",
        MeasuringUnit.Milliliter => "ml",
        MeasuringUnit.Liter => "l",
        MeasuringUnit.Piece => "Stück",
        MeasuringUnit.Tablespoon => "EL",
        MeasuringUnit.Teaspoon => "TL",
        MeasuringUnit.Pinch => "Prise",
        _ => unit.ToString()
    };

    public static string ToLabel(this FoodCategory category) => category switch
    {
        FoodCategory.Other => "Sonstiges",
        FoodCategory.Vegetable => "Gemüse",
        FoodCategory.Fruit => "Obst",
        FoodCategory.Dairy => "Milchprodukte",
        FoodCategory.Meat => "Fleisch",
        FoodCategory.Fish => "Fisch",
        FoodCategory.Grain => "Getreide",
        FoodCategory.Spice => "Gewürze",
        FoodCategory.Beverage => "Getränke",
        _ => category.ToString()
    };

    public static string ToLabel(this DietType diet) => diet switch
    {
        DietType.Omnivore => "mit Fleisch",
        DietType.Pescetarian => "pescetarisch",
        DietType.Vegetarian => "vegetarisch",
        DietType.Vegan => "vegan",
        _ => diet.ToString()
    };

    public static string ToLabel(this Allergen allergen) => allergen switch
    {
        Allergen.Gluten => "Gluten",
        Allergen.Crustaceans => "Krebstiere",
        Allergen.Eggs => "Eier",
        Allergen.Fish => "Fisch",
        Allergen.Peanuts => "Erdnüsse",
        Allergen.Soy => "Soja",
        Allergen.Milk => "Milch",
        Allergen.Nuts => "Schalenfrüchte",
        Allergen.Celery => "Sellerie",
        Allergen.Mustard => "Senf",
        Allergen.Sesame => "Sesam",
        Allergen.Sulphites => "Sulfite",
        Allergen.Lupin => "Lupinen",
        Allergen.Molluscs => "Weichtiere",
        _ => allergen.ToString()
    };

    public static string ToLabel(this StorageKind kind) => kind switch
    {
        StorageKind.Ambient => "Raumtemperatur",
        StorageKind.Fridge => "Kühlschrank",
        StorageKind.Freezer => "Gefrierschrank",
        _ => kind.ToString()
    };

    public static string ToLabel(this JobStatus status) => status switch
    {
        JobStatus.Pending => "geplant",
        JobStatus.Running => "läuft",
        JobStatus.Done => "fertig",
        JobStatus.Failed => "abgebrochen",
        JobStatus.Cancelled => "abgesagt",
        _ => status.ToString()
    };

    public static string ToLabel(this DosingKind dosing) => dosing switch
    {
        DosingKind.NotDosable => "nicht dosierbar",
        DosingKind.Granular => "rieselfähig",
        DosingKind.Liquid => "flüssig",
        DosingKind.Paste => "pastös",
        _ => dosing.ToString()
    };

    public static string ToLabel(this CookingStepKind kind) => kind switch
    {
        CookingStepKind.Manual => "Handarbeit",
        CookingStepKind.Dose => "Dosieren",
        CookingStepKind.Heat => "Erhitzen",
        CookingStepKind.Wait => "Warten",
        CookingStepKind.Transport => "Transportieren",
        CookingStepKind.Mix => "Rühren",
        _ => kind.ToString()
    };

    public static string ToLabel(this StockMovementKind kind) => kind switch
    {
        StockMovementKind.Added => "eingelagert",
        StockMovementKind.Consumed => "verbraucht",
        StockMovementKind.Discarded => "weggeworfen",
        StockMovementKind.Corrected => "korrigiert",
        _ => kind.ToString()
    };

    // Kommt noch etwas, oder ist der Job erledigt?
    public static bool IsOpen(this JobStatus status) => status is JobStatus.Pending or JobStatus.Running;

    public static string ToIcon(this StorageKind kind) => kind switch
    {
        StorageKind.Fridge => MudBlazor.Icons.Material.Filled.Kitchen,
        StorageKind.Freezer => MudBlazor.Icons.Material.Filled.AcUnit,
        _ => MudBlazor.Icons.Material.Filled.Inventory,
    };

    public static string ToLabel(this TimeSpan duration) =>
        duration.TotalHours >= 1
            ? $"{(int)duration.TotalHours} h {duration.Minutes} min"
            : $"{(int)duration.TotalMinutes} min";

    // Die API liefert UTC, angezeigt wird lokale Zeit des Geräts.
    public static string ToLocalLabel(this DateTime utc) => utc.ToLocalTime().ToString("ddd, dd.MM.yyyy HH:mm");
}
