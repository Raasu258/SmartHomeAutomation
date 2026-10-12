using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IStoreService
{
    Task<IReadOnlyList<StoreDto>> GetAllAsync(CancellationToken ct = default);
    Task<StoreDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StoreDto> CreateAsync(CreateStoreRequest request, CancellationToken ct = default);
    Task<StoreDto?> UpdateAsync(Guid id, UpdateStoreRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
