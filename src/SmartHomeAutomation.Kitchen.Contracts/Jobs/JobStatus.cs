namespace SmartHomeAutomation.Kitchen.Contracts.Jobs;

//   Pending ──► Running ──► Done
//      │           └──────► Failed
//      └──► Cancelled
public enum JobStatus
{
    Pending,     // geplant, noch änderbar
    Running,     // Zutaten sind reserviert
    Done,        // Zutaten sind verbraucht
    Failed,      // abgebrochen: nur Verluste sind abgebucht
    Cancelled    // nie gestartet
}
