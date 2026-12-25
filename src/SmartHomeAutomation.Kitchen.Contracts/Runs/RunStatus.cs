namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// Warten an zwei Töpfen gleichzeitig Fragen, zählt die schlimmere: Störung vor Handarbeit.
public enum RunStatus
{
    Cooking,            // es läuft, niemand wird gebraucht
    WaitingForPerson,   // jemand muss etwas von Hand machen und bestätigen
    Faulted,            // ein Schritt ist schiefgegangen: wiederholen, überspringen oder stoppen. Die anderen Töpfe kochen weiter
    Finished,
    Stopped
}
