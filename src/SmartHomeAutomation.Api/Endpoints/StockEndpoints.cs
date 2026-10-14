using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Api.Endpoints;

internal static class StockEndpoints
{
    private const string GetStockEntryById = nameof(GetStockEntryById);

    public static IEndpointRouteBuilder MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/inventory/stock").WithTags("Inventory: Bestand");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:guid}", GetById).WithName(GetStockEntryById);
        group.MapPost("/", Add);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<StockEntryDto>>> GetAll(
        IStockService stock, CancellationToken ct, Guid? productId = null, Guid? locationId = null) =>
        TypedResults.Ok(await stock.GetAllAsync(productId, locationId, ct));

    private static async Task<Results<Ok<StockEntryDto>, NotFound>> GetById(
        Guid id, IStockService stock, CancellationToken ct) =>
        await stock.GetByIdAsync(id, ct) is { } entry ? TypedResults.Ok(entry) : TypedResults.NotFound();

    // Einlagern. Legt immer eine neue Charge an, auch wenn vom Produkt schon etwas da ist.
    private static async Task<CreatedAtRoute<StockEntryDto>> Add(
        AddToStockRequest request, IStockService stock, CancellationToken ct)
    {
        var entry = await stock.AddAsync(request, ct);
        return TypedResults.CreatedAtRoute(entry, GetStockEntryById, new { id = entry.Id });
    }
}
