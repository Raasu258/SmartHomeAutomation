using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Wie eine Maschine das Rezept kocht. Mengen gelten für die Portionen des Rezepts.
// IsOutdated: Das Rezept wurde danach geändert. Erst prüfen und neu speichern, vorher kocht die Küche es nicht.
// Issues: warum es nicht ganz ohne Hilfe geht. Leer = eine voll ausgestattete Küche schafft es allein.
public sealed record MachineRecipeDto(
    IReadOnlyList<MachineStepDto> Steps,
    bool IsOutdated,
    DateTime UpdatedAt,
    IReadOnlyList<string> Issues);

public sealed record MachineStepDto(
    int Order,
    MachineStepKind Kind,
    int? RecipeStep,
    string? Instruction,
    Guid? ProductId,
    string? ProductName,
    decimal? Amount,
    MeasuringUnit? Unit,
    int? TargetTemperature,
    int Seconds,
    int? Power);
