namespace SmartHomeAutomation.Inventory.Contracts;

// Warum sich der Bestand geändert hat.
public enum StockMovementKind
{
    Added,       // eingelagert (von Hand, per Scan oder Kassenzettel)
    Consumed,    // verbraucht, auch durch einen fertigen Job
    Discarded,   // weggeworfen oder bei einem abgebrochenen Job verloren gegangen
    Corrected    // nachgezählt, kann mehr oder weniger sein
}
