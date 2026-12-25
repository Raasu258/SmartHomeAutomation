using Microsoft.AspNetCore.Http.HttpResults;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Api.Endpoints;

// Der Bauplan der Küche und ihr aktueller Zustand, für das 3D-Modell (Web/wwwroot/twin).
internal static class StationEndpoints
{
    public static IEndpointRouteBuilder MapStationEndpoints(this IEndpointRouteBuilder app)
    {
        var kitchen = app.MapGroup("/api/kitchen").WithTags("Kitchen: Stationen");
        kitchen.MapGet("/live", GetLive);
        kitchen.MapPut("/live/speed", ChangeSpeed);

        var stations = kitchen.MapGroup("/stations");
        stations.MapPost("/", Create);
        stations.MapPut("/{id:guid}", Update);
        stations.MapDelete("/{id:guid}", Delete);
        stations.MapDelete("/", DeleteAll);
        stations.MapPost("/default", CreateDefault);
        stations.MapPost("/{id:guid}/dock", Dock);

        stations.MapPut("/{id:guid}/controller", Connect);
        stations.MapPut("/{id:guid}/wires/{signal}", ChangePin);

        stations.MapPut("/{id:guid}/contents/{productId:guid}", ChangeContent);
        stations.MapPost("/{id:guid}/contents/copy", CopyStock);

        stations.MapPost("/{id:guid}/vessels", AddVessel);
        kitchen.MapDelete("/vessels/{id:guid}", DeleteVessel);
        kitchen.MapPost("/vessels/{id:guid}/washed", WashVessel);

        stations.MapPost("/{id:guid}/refill", Refill);
        stations.MapPost("/{id:guid}/reset", Reset);

        stations.MapPost("/{id:guid}/test", Test);

        // Störungen zum Üben, nur im Simulator
        stations.MapPost("/{id:guid}/break", Break);
        stations.MapPost("/{id:guid}/cut-water", CutWater);
        stations.MapPost("/{id:guid}/leak", Leak);
        stations.MapPost("/{id:guid}/clog", Clog);

        return app;
    }

    private static async Task<Ok<KitchenLiveDto>> GetLive(IStationService service, CancellationToken ct) =>
        TypedResults.Ok(await service.GetLiveAsync(ct));

    private static async Task<NoContent> ChangeSpeed(ChangeSpeedRequest request, IStationService service, CancellationToken ct)
    {
        await service.ChangeSpeedAsync(request.Speed, ct);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<StationDto>> Create(StationRequest request, IStationService service, CancellationToken ct) =>
        TypedResults.Ok(await service.CreateAsync(request, ct));

    private static async Task<Results<Ok<StationDto>, NotFound>> Update(
        Guid id, StationRequest request, IStationService service, CancellationToken ct) =>
        await service.UpdateAsync(id, request, ct) is { } station ? TypedResults.Ok(station) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Delete(Guid id, IStationService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<NoContent> DeleteAll(IStationService service, CancellationToken ct)
    {
        await service.DeleteAllAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> ChangeContent(
        Guid id, Guid productId, ChangeStoredItemRequest request, IStorageContentService service, CancellationToken ct) =>
        await service.ChangeAsync(id, productId, request.Amount, request.IsFrozen, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> CopyStock(
        Guid id, CopyStockRequest request, IStorageContentService service, CancellationToken ct) =>
        await service.CopyStockAsync(id, request.StorageLocationId, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> AddVessel(
        Guid id, AddVesselRequest request, IVesselService service, CancellationToken ct) =>
        await service.AddAsync(id, request.Kind, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> DeleteVessel(Guid id, IVesselService service, CancellationToken ct) =>
        await service.DeleteAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> WashVessel(Guid id, IVesselService service, CancellationToken ct) =>
        await service.WashAsync(id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Legt auch die Beispielprodukte an, falls sie fehlen: Ohne Nudeln kein Nudel-Dosierer.
    private static async Task<NoContent> CreateDefault(IProductSeeder products, IStationService service, CancellationToken ct, bool replace = false)
    {
        await service.CreateDefaultAsync(await products.SeedAsync(ct), replace, ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<StationDto>, NotFound>> Dock(Guid id, IStationService service, CancellationToken ct) =>
        await service.DockAsync(id, ct) is { } station ? TypedResults.Ok(station) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> Connect(
        Guid id, ConnectStationRequest request, IWiringService service, CancellationToken ct) =>
        await service.ConnectAsync(id, request.ControllerId, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> ChangePin(
        Guid id, Signal signal, ChangePinRequest request, IWiringService service, CancellationToken ct) =>
        await service.ChangePinAsync(id, signal, request.Pin, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static Task<Results<NoContent, NotFound>> Refill(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.Refill, service, ct);

    private static Task<Results<NoContent, NotFound>> Reset(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.Reset, service, ct);

    private static async Task<Results<Ok<StationTestDto>, NotFound>> Test(
        Guid id, TestStationRequest request, IStationService service, CancellationToken ct) =>
        await service.TestAsync(id, request, ct) is { } test ? TypedResults.Ok(test) : TypedResults.NotFound();

    private static Task<Results<NoContent, NotFound>> Break(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.Break, service, ct);

    private static Task<Results<NoContent, NotFound>> CutWater(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.CutWater, service, ct);

    private static Task<Results<NoContent, NotFound>> Leak(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.Leak, service, ct);

    private static Task<Results<NoContent, NotFound>> Clog(Guid id, IStationService service, CancellationToken ct) =>
        SendAsync(id, StationAction.Clog, service, ct);

    private static async Task<Results<NoContent, NotFound>> SendAsync(
        Guid id, StationAction action, IStationService service, CancellationToken ct) =>
        await service.SendAsync(id, action, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
}
