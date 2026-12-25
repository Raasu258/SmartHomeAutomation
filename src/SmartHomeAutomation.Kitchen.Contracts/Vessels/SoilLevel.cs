namespace SmartHomeAutomation.Kitchen.Contracts.Vessels;

// Wie schmutzig ein Topf oder eine Dose ist. Aufsteigend: Die schlimmste Zutat entscheidet.
// Was daraus folgt, steht in Kitchen/Application/Cooking/Hygiene.cs.
public enum SoilLevel
{
    Clean,
    Water,     // nur Wasser
    Plant,     // Körniges ohne Tierisches: Nudeln, Reis, Zucker, Erbsen
    Residue,   // klebt oder verdirbt: Milch, Öl, Sauce
    Raw        // Fleisch, Fisch, Ei
}
