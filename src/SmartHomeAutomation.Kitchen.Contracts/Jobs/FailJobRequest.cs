using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Kitchen.Contracts.Jobs;

// Was beim Abbruch verloren ging (angebrannt, schon im Topf). Leere Liste = nichts, alles geht zurück in den Bestand.
public sealed record FailJobRequest(IReadOnlyList<ProductAmount> Lost);
