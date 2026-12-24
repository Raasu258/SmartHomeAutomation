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
        group.MapPost("/{id:guid}/move", Move);
        group.MapPut("/{id:guid}", Correct);
        group.MapPost("/{id:guid}/discard", Discard);
        group.MapDelete("/{id:guid}", Remove);
        group.MapGet("/reserved", GetReserved);
        group.MapGet("/movements", GetMovements);

        // Verbrauchen gehört zum Produkt, nicht zu einer Charge: Welche Chargen es trifft, entscheidet der Server.
        app.MapPost("/api/inventory/products/{id:guid}/consume", Consume).WithTags("Inventory: Bestand");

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

    // Zu wenig Bestand → ConflictException → 409 über den DomainExceptionHandler.
    private static async Task<Results<NoContent, NotFound>> Consume(
        Guid id, ConsumeStockRequest request, IStockService stock, CancellationToken ct) =>
        await stock.ConsumeAsync(id, request, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Nachgezählt: Menge und MHD richtigstellen.
    private static async Task<Results<Ok<StockEntryDto>, NotFound>> Correct(
        Guid id, CorrectStockEntryRequest request, IStockService stock, CancellationToken ct) =>
        await stock.CorrectAsync(id, request, ct) is { } entry ? TypedResults.Ok(entry) : TypedResults.NotFound();

    // Einen Teil einer Charge wegwerfen.
    private static async Task<Results<NoContent, NotFound>> Discard(
        Guid id, DiscardStockRequest request, IStockService stock, CancellationToken ct) =>
        await stock.DiscardAsync(id, request, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Was laufende Jobs gerade zurückgelegt haben, pro Produkt.
    private static async Task<Ok<IReadOnlyList<ProductAmount>>> GetReserved(
        IStockReservationService reservations, CancellationToken ct) =>
        TypedResults.Ok(await reservations.GetTotalsAsync(ct));

    // Verlauf: was wann eingelagert, verbraucht, weggeworfen oder korrigiert wurde. Neueste zuerst.
    private static async Task<Ok<IReadOnlyList<StockMovementDto>>> GetMovements(
        IStockService stock, CancellationToken ct, Guid? productId = null, int take = 100) =>
        TypedResults.Ok(await stock.GetMovementsAsync(productId, take, ct));

    // Charge komplett ausbuchen (weggeworfen, verschenkt).
    private static async Task<Results<NoContent, NotFound>> Remove(
        Guid id, IStockService stock, CancellationToken ct) =>
        await stock.RemoveAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Charge an einen anderen Lagerort umbuchen.
    private static async Task<Results<Ok<StockEntryDto>, NotFound>> Move(
        Guid id, MoveStockEntryRequest request, IStockService stock, CancellationToken ct) =>
        await stock.MoveAsync(id, request, ct) is { } entry ? TypedResults.Ok(entry) : TypedResults.NotFound();
}
