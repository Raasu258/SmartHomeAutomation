namespace SmartHomeAutomation.Inventory.Contracts;

// Kann eine Maschine die Zutat abmessen, und mit welcher Art Dosierer? (siehe src/vision)
// Ob es noch niemand angegeben hat, sagt null (DosingKind?), nicht ein eigener Wert.
public enum DosingKind
{
    NotDosable,   // Zwiebel, Ei: muss vorher jemand schälen, schneiden, aufschlagen
    Granular,     // trocken und rieselfähig: Reis, Mehl, Salz
    Liquid,       // Wasser, Milch, Öl
    Paste         // Tomatenmark, Joghurt
}
