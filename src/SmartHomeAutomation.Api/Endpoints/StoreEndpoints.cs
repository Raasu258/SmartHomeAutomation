using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stores;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class StoreEndpoints
{
    private const string GetStoreById = nameof(GetStoreById);

    public static IEndpointRouteBuilder MapStoreEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/stores").WithTags("Inventory: Läden");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetStoreById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<StoreDto>>> GetAll(IStoreService stores, CancellationToken ct) =>
        TypedResults.Ok(await stores.GetAllAsync(ct));

    private static async Task<Results<Ok<StoreDto>, NotFound>> GetById(
        Guid id, IStoreService stores, CancellationToken ct) =>
        await stores.GetByIdAsync(id, ct) is { } store ? TypedResults.Ok(store) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<StoreDto>> Create(
        CreateStoreRequest request, IStoreService stores, CancellationToken ct)
    {
        var store = await stores.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(store, GetStoreById, new { id = store.Id });
    }

    private static async Task<Results<Ok<StoreDto>, NotFound>> Update(
        Guid id, UpdateStoreRequest request, IStoreService stores, CancellationToken ct) =>
        await stores.UpdateAsync(id, request, ct) is { } store ? TypedResults.Ok(store) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IStoreService stores, CancellationToken ct) =>
        await stores.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
