namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductSeeder
{
    Task<IReadOnlyDictionary<string, Guid>> SeedAsync(CancellationToken ct = default);
    
}