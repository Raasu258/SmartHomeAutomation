namespace SmartHomeAutomation.Inventory.Application.Contracts;

// Fragt andere Module, ob sie ein Produkt noch verwenden (Kitchen: in einem Rezept).
// Inventory definiert nur die Frage, die Antwort registriert das jeweilige Modul. So kennt Inventory
// Kitchen weiterhin nicht, die Abhängigkeit zeigt nur von Kitchen zu Inventory (Dependency Inversion).
public interface IProductUsageCheck
{
    Task<bool> IsInUseAsync(Guid productId, CancellationToken ct = default);
}
