namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Was in einem Schritt des Maschinenrezepts passiert. Die Arten entsprechen den Fähigkeiten aus
// src/vision/automation-principles.md. Transport fehlt absichtlich: Wohin der Topf muss, ergibt sich aus den Stationen,
// und die kennt erst der KitchenPlanner.
public enum MachineStepKind
{
    Dose,     // ein Produkt abmessen und zugeben
    Heat,     // auf TargetTemperature bringen, dann Seconds lang halten
    Mix,      // Seconds lang rühren
    Wait,     // nur Zeit abwarten: quellen, ruhen
    Drain,    // Wasser abgießen
    Manual    // macht ein Mensch: schneiden, anrichten
}
