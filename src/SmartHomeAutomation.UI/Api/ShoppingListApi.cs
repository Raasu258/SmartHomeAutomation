using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.UI.Api;

public sealed class ShoppingListApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/kitchen/shopping-list";

    // Der Server rechnet bei jedem Abruf neu aus, was fehlt.
    public Task<IReadOnlyList<ShoppingItemDto>> GetAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ShoppingItemDto>>(Base, ct);

    public Task<ShoppingItemDto> AddAsync(string text, CancellationToken ct = default) =>
        PostAsync<ShoppingItemDto>(Base, new AddShoppingItemRequest(text), ct);

    public Task<ShoppingItemDto> SetDoneAsync(Guid id, bool isDone, CancellationToken ct = default) =>
        PutAsync<ShoppingItemDto>($"{Base}/{id}", new UpdateShoppingItemRequest(isDone), ct);

    // Nur für freien Text. Berechnete Zeilen lehnt der Server ab (409).
    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);
}
