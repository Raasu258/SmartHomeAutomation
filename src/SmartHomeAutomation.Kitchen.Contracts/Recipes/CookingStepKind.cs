namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Was in einem Schritt passiert, so dass es auch eine Maschine versteht. Die Arten entsprechen den Fähigkeiten aus
// src/vision/automation-principles.md. Der Name des Schritts bleibt Text für Menschen.
public enum CookingStepKind
{
    Manual,      // macht ein Mensch: schneiden, anrichten. Standard für neue und alte Schritte.
    Dose,        // Zutaten dieses Schritts abmessen und zugeben
    Heat,        // auf TargetTemperature bringen und für Duration halten
    Wait,        // nur Zeit abwarten: quellen, ruhen
    Transport,   // zur nächsten Station bewegen
    Mix          // rühren
}
