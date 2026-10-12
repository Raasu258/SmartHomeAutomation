using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.UI.Api;

public sealed class StoresApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/stores";

    public Task<IReadOnlyList<StoreDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StoreDto>>(Base, ct);

    public Task<StoreDto> CreateAsync(CreateStoreRequest request, CancellationToken ct = default) =>
        PostAsync<StoreDto>(Base, request, ct);

    public Task<StoreDto> UpdateAsync(Guid id, UpdateStoreRequest request, CancellationToken ct = default) =>
        PutAsync<StoreDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
