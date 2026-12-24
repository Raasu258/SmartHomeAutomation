using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Shopping;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class ShoppingListEndpoints
{
    public static IEndpointRouteBuilder MapShoppingListEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/kitchen/shopping-list").WithTags("Kitchen: Einkaufsliste");

        group.MapGet("/", Get);
        group.MapPost("/", Add);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    // Immer aktuell: Was fehlt, wird bei jedem Abruf neu berechnet.
    private static async Task<Ok<IReadOnlyList<ShoppingItemDto>>> Get(IShoppingListService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetAsync(ct));

    private static async Task<Ok<ShoppingItemDto>> Add(
        AddShoppingItemRequest request, IShoppingListService service, CancellationToken ct) =>
        TypedResults.Ok(await service.AddAsync(request, ct));

    // Abhaken oder wieder öffnen.
    private static async Task<Results<Ok<ShoppingItemDto>, NotFound>> Update(
        Guid id, UpdateShoppingItemRequest request, IShoppingListService service, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } item ? TypedResults.Ok(item) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(Guid id, IShoppingListService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
