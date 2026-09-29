namespace SmartHomeAutomation.SharedKernel;

// Fachlicher Konflikt mit dem aktuellen Datenstand (Name schon vergeben, Rezept steckt noch in einem Job).
// Eigener Typ statt InvalidOperationException: Die wirft auch das Framework bei echten Programmierfehlern,
// und die sollen ein 500 werden, kein 409.
public sealed class ConflictException(string message) : Exception(message);
