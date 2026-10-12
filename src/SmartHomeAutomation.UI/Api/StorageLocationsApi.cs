using SmartHomeAutomation.Inventory.Contracts.StorageLocations;

namespace SmartHomeAutomation.UI.Api;

public sealed class StorageLocationsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/locations";

    public Task<IReadOnlyList<StorageLocationDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StorageLocationDto>>(Base, ct);

    public Task<StorageLocationDto> CreateAsync(CreateStorageLocationRequest request, CancellationToken ct = default) =>
        PostAsync<StorageLocationDto>(Base, request, ct);

    public Task<StorageLocationDto> UpdateAsync(Guid id, UpdateStorageLocationRequest request, CancellationToken ct = default) =>
        PutAsync<StorageLocationDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
