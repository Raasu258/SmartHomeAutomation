using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.StorageLocations;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class StorageLocationEndpoints
{
    private const string GetStorageLocationById = nameof(GetStorageLocationById);

    public static IEndpointRouteBuilder MapStorageLocationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/locations").WithTags("Inventory: Lagerorte");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetStorageLocationById);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<StorageLocationDto>>> GetAll(
        IStorageLocationService locations, CancellationToken ct) =>
        TypedResults.Ok(await locations.GetAllAsync(ct));

    private static async Task<Results<Ok<StorageLocationDto>, NotFound>> GetById(
        Guid id, IStorageLocationService locations, CancellationToken ct) =>
        await locations.GetByIdAsync(id, ct) is { } location ? TypedResults.Ok(location) : TypedResults.NotFound();

    private static async Task<CreatedAtRoute<StorageLocationDto>> Create(
        CreateStorageLocationRequest request, IStorageLocationService locations, CancellationToken ct)
    {
        var location = await locations.CreateAsync(request, ct);
        return TypedResults.CreatedAtRoute(location, GetStorageLocationById, new { id = location.Id });
    }

    private static async Task<Results<Ok<StorageLocationDto>, NotFound>> Update(
        Guid id, UpdateStorageLocationRequest request, IStorageLocationService locations, CancellationToken ct) =>
        await locations.UpdateAsync(id, request, ct) is { } location ? TypedResults.Ok(location) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, IStorageLocationService locations, CancellationToken ct) =>
        await locations.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
