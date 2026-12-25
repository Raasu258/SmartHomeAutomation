using System.Globalization;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.UI;

// Anzeigetexte. Die API bleibt bei den englischen Enum-Namen.
// Die Kürzel der Einheiten (g, ml) stehen in Inventory.Contracts, weil auch die Api sie für Benachrichtigungen braucht.
public static class Labels
{
    public static string ToLabel(this FoodCategory category) => category switch
    {
        FoodCategory.Other => T("Sonstiges"),
        FoodCategory.Vegetable => T("Gemüse"),
        FoodCategory.Fruit => T("Obst"),
        FoodCategory.Dairy => T("Milchprodukte"),
        FoodCategory.Meat => T("Fleisch"),
        FoodCategory.Fish => T("Fisch"),
        FoodCategory.Grain => T("Getreide"),
        FoodCategory.Spice => T("Gewürze"),
        FoodCategory.Beverage => T("Getränke"),
        _ => category.ToString()
    };

    public static string ToLabel(this DietType diet) => diet switch
    {
        DietType.Omnivore => T("mit Fleisch"),
        DietType.Pescetarian => T("pescetarisch"),
        DietType.Vegetarian => T("vegetarisch"),
        DietType.Vegan => T("vegan"),
        _ => diet.ToString()
    };

    public static string ToLabel(this Allergen allergen) => allergen switch
    {
        Allergen.Gluten => T("Gluten"),
        Allergen.Crustaceans => T("Krebstiere"),
        Allergen.Eggs => T("Eier"),
        Allergen.Fish => T("Fisch"),
        Allergen.Peanuts => T("Erdnüsse"),
        Allergen.Soy => T("Soja"),
        Allergen.Milk => T("Milch"),
        Allergen.Nuts => T("Schalenfrüchte"),
        Allergen.Celery => T("Sellerie"),
        Allergen.Mustard => T("Senf"),
        Allergen.Sesame => T("Sesam"),
        Allergen.Sulphites => T("Sulfite"),
        Allergen.Lupin => T("Lupinen"),
        Allergen.Molluscs => T("Weichtiere"),
        _ => allergen.ToString()
    };

    public static string ToLabel(this StorageKind kind) => kind switch
    {
        StorageKind.Ambient => T("Raumtemperatur"),
        StorageKind.Fridge => T("Kühlschrank"),
        StorageKind.Freezer => T("Gefrierschrank"),
        _ => kind.ToString()
    };

    public static string ToLabel(this JobStatus status) => status switch
    {
        JobStatus.Pending => T("geplant"),
        JobStatus.Running => T("läuft"),
        JobStatus.Done => T("fertig"),
        JobStatus.Failed => T("abgebrochen"),
        JobStatus.Cancelled => T("abgesagt"),
        _ => status.ToString()
    };

    public static string ToLabel(this DosingKind dosing) => dosing switch
    {
        DosingKind.NotDosable => T("nicht dosierbar"),
        DosingKind.Granular => T("rieselfähig"),
        DosingKind.Liquid => T("flüssig"),
        DosingKind.Paste => T("pastös"),
        _ => dosing.ToString()
    };

    public static string ToLabel(this MachineStepKind kind) => kind switch
    {
        MachineStepKind.Dose => T("Dosieren"),
        MachineStepKind.Heat => T("Erhitzen"),
        MachineStepKind.Mix => T("Rühren"),
        MachineStepKind.Wait => T("Warten"),
        MachineStepKind.Drain => T("Abgießen"),
        MachineStepKind.Manual => T("Handarbeit"),
        _ => kind.ToString()
    };

    public static string ToIcon(this MachineStepKind kind) => kind switch
    {
        MachineStepKind.Dose => MudBlazor.Icons.Material.Filled.Scale,
        MachineStepKind.Heat => MudBlazor.Icons.Material.Filled.LocalFireDepartment,
        MachineStepKind.Mix => MudBlazor.Icons.Material.Filled.Cyclone,
        MachineStepKind.Wait => MudBlazor.Icons.Material.Filled.HourglassEmpty,
        MachineStepKind.Drain => MudBlazor.Icons.Material.Filled.FilterAlt,
        _ => MudBlazor.Icons.Material.Filled.PanTool,
    };

    public static string ToLabel(this StockMovementKind kind) => kind switch
    {
        StockMovementKind.Added => T("eingelagert"),
        StockMovementKind.Consumed => T("verbraucht"),
        StockMovementKind.Discarded => T("weggeworfen"),
        StockMovementKind.Corrected => T("korrigiert"),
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

    // Mit Sekunden, für Maschinenschritte: 45 s, 10 min, 1:30 min
    public static string ToExactLabel(this TimeSpan duration) =>
        duration.TotalMinutes < 1 ? $"{duration.Seconds} s"
        : duration.Seconds == 0 ? $"{(int)duration.TotalMinutes} min"
        : $"{(int)duration.TotalMinutes}:{duration.Seconds:00} min";

    // Die API liefert UTC, angezeigt wird lokale Zeit des Geräts.
    public static string ToLocalLabel(this DateTime utc) => utc.ToLocalTime().ToString($"ddd, {DateFormat} HH:mm");

    // 24.12.2026 oder 24/12/2026, je nach Sprache
    public static string DateFormat => CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
}
