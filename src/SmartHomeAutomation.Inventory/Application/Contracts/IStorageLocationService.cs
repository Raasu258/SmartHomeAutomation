using SmartHomeAutomation.Inventory.Contracts.StorageLocations;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IStorageLocationService
{
    Task<IReadOnlyList<StorageLocationDto>> GetAllAsync(CancellationToken ct = default);
    Task<StorageLocationDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<StorageLocationDto> CreateAsync(CreateStorageLocationRequest request, CancellationToken ct = default);
    Task<StorageLocationDto?> UpdateAsync(Guid id, UpdateStorageLocationRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
