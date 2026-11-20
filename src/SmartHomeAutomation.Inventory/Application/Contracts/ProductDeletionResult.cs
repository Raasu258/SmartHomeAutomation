namespace SmartHomeAutomation.Inventory.Application.Contracts;

public enum ProductDeletionResult
{
    NotFound,
    Deleted,             // sofort endgültig gelöscht
    DeletionRequested    // noch Bestand oder in einem Rezept: archiviert und zum Löschen vorgemerkt
}
