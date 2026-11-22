namespace SmartHomeAutomation.Inventory.Contracts.Receipts;

// "Fehlende anlegen" im Kassenzettel-Dialog: Für jede Zeile ohne Zuordnung Produkt und Variante anlegen.
// Gibt es schon ein Produkt mit (fast) diesem Namen ("Türk. Apfeltee" ~ "TUERK APFELTEE"), wird es verwendet statt
// verdoppelt. Gibt es dort schon eine Variante mit diesem Bon-Text, ebenso.
// Text: Bon-Text, wird Name der Variante. ProductName: Name für ein neues Produkt (vom Nutzer im Dialog lesbar gemacht).
// Unit, DefaultStorageLocationId und IsFood gelten nur für neu angelegte Produkte, bestehende bleiben unverändert.
public sealed record CreateReceiptProductsRequest(IReadOnlyList<CreateReceiptProductEntry> Entries);

public sealed record CreateReceiptProductEntry(string Text, string ProductName, MeasuringUnit Unit, Guid? DefaultStorageLocationId, bool IsFood);
