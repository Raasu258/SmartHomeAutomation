using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class StationService(
    KitchenDbContext db, IProductCatalog catalog, IStationGateway gateway, IKitchenRunner runner, KitchenClock clock) : IStationService
{
    public async Task<KitchenLiveDto> GetLiveAsync(CancellationToken ct = default)
    {
        var stations = (await LoadAsync(ct))
            .Select(s => new LiveStationDto(s, s.Kind.IsDevice(), Translate(gateway.GetState(s.Id))))
            .ToList();
        return new KitchenLiveDto(gateway.IsConnected, clock.Speed, stations, runner.Current);
    }

    public async Task<KitchenLayout> GetLayoutAsync(CancellationToken ct = default)
    {
        var stations = (await LoadAsync(ct))
            .Select(s => new LayoutStation(s.Id, s.Name, s.Kind, s.IsSimulated, s.Placement.X, s.Placement.Z,
                s.Placement.Width, s.Placement.Rotation, s.Unit, s.Capacity))
            .ToList();
        return new KitchenLayout(clock.Speed, stations);
    }

    public async Task<StationDto> CreateAsync(StationRequest request, CancellationToken ct = default)
    {
        EnsureNotCooking();
        await EnsureDosableAsync(request.ProductId, ct);

        var station = new Station(
            request.Name, request.Kind, request.Placement, request.IsSimulated, request.ProductId, request.Capacity);
        db.Stations.Add(station);
        await SaveAsync(station, ct);
        return await ToDtoAsync(station, ct);
    }

    public async Task<StationDto?> UpdateAsync(Guid id, StationRequest request, CancellationToken ct = default)
    {
        EnsureNotCooking();
        var station = await db.Stations.Include(s => s.Contents).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (station is null)
            return null;
        if (station.Kind != request.Kind)
            throw new ArgumentException(T($"'{station.Name}' bleibt {station.Kind}. Für eine andere Art löschen und neu anlegen."));
        if (station.ProductId != request.ProductId)
            await EnsureDosableAsync(request.ProductId, ct);

        station.Change(request.Name, request.Placement, request.IsSimulated, request.ProductId, request.Capacity);
        await SaveAsync(station, ct);
        return await ToDtoAsync(station, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        EnsureNotCooking();
        return await db.Stations.Where(s => s.Id == id).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task DeleteAllAsync(CancellationToken ct = default)
    {
        EnsureNotCooking();
        await db.Stations.ExecuteDeleteAsync(ct);
    }

    public async Task CreateExampleAsync(IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct = default)
    {
        EnsureNotCooking();
        if (await db.Stations.AnyAsync(ct))
            throw new ConflictException(T("In der Küche steht schon etwas."));

        db.Stations.AddRange(ExampleKitchen.Build(productIds));
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> SendAsync(Guid id, StationAction action, CancellationToken ct = default)
    {
        EnumGuard.ThrowIfUndefined(action);
        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (station is null)
            return false;

        var allowed = action switch
        {
            StationAction.Refill => station.Kind == StationKind.Doser,
            StationAction.Reset => station.Kind.IsDevice(),
            StationAction.Break => station.IsSimulated,
            StationAction.CutWater or StationAction.Leak => station is { IsSimulated: true, Kind: StationKind.Water },
            _ => false   // Arbeit verteilt nur der KitchenRunner
        };
        if (!allowed)
            throw new ConflictException(T($"'{station.Name}' kann das nicht: {action}."));
        if (gateway.GetState(id) is null)
            throw new ConflictException(T($"'{station.Name}' meldet sich nicht."));

        await gateway.SendAsync(id, StationCommand.New(action), ct);
        return true;
    }

    public async Task ChangeSpeedAsync(int speed, CancellationToken ct = default)
    {
        // Ein echter Herd kocht nicht schneller, nur die Steuerung würde zu früh weitermachen.
        var stations = await db.Stations.AsNoTracking().ToListAsync(ct);
        if (speed != 1 && stations.FirstOrDefault(s => s.Kind.IsDevice() && !s.IsSimulated) is { } real)
            throw new ConflictException(T($"Kein Zeitraffer mit echten Geräten: '{real.Name}' ist nicht simuliert."));
        clock.Speed = speed;
    }

    // Die Station kennt die Sprache des Nutzers nicht und meldet Störungen auf Deutsch.
    private static StationState? Translate(StationState? state) =>
        state?.Error is { } error ? state with { Error = T(error) } : state;

    private void EnsureNotCooking()
    {
        if (runner.IsActive)
            throw new ConflictException(T("Während gekocht wird, lässt sich die Küche nicht umbauen."));
    }

    private async Task SaveAsync(Station station, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        if (station.Kind.IsDevice() && !station.IsSimulated)
            clock.Speed = 1;   // siehe ChangeSpeedAsync
    }

    // Wer überhaupt ein Produkt braucht, prüft die Entity. Ob es das gibt, weiß nur der Katalog.
    private async Task EnsureDosableAsync(Guid? productId, CancellationToken ct)
    {
        if (productId is not { } id)
            return;
        var product = await catalog.GetByIdAsync(id, ct) ?? throw new ArgumentException(T($"Unbekanntes Produkt {id}."));
        if (product.Food?.Dosing is null or DosingKind.NotDosable)
            throw new ArgumentException(T($"'{product.Name}' ist nicht als dosierbar eingetragen (Katalog → Bearbeiten)."));
    }

    private async Task<IReadOnlyList<StationDto>> LoadAsync(CancellationToken ct)
    {
        var stations = await db.Stations.AsNoTracking().Include(s => s.Contents).OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        var products = await catalog.GetByIdsAsync(stations.SelectMany(ProductsIn), ct);
        return stations.Select(s => ToDto(s, products)).ToList();
    }

    private async Task<StationDto> ToDtoAsync(Station station, CancellationToken ct) =>
        ToDto(station, await catalog.GetByIdsAsync(ProductsIn(station), ct));

    private static IEnumerable<Guid> ProductsIn(Station station) =>
        station.Contents.Select(i => i.ProductId).Concat(station.ProductId is { } id ? [id] : []);

    private static StationDto ToDto(Station station, IReadOnlyDictionary<Guid, ProductDto> products)
    {
        var product = station.ProductId is { } id ? products.GetValueOrDefault(id) : null;
        var productName = station.ProductId is { } known ? RecipeMappings.NameOf(known, products) : null;
        var contents = station.Contents
            .Select(i => new StoredItemDto(
                i.ProductId, RecipeMappings.NameOf(i.ProductId, products), products.GetValueOrDefault(i.ProductId)?.DefaultUnit, i.Amount))
            .OrderBy(i => i.ProductName)
            .ToList();
        return new StationDto(station.Id, station.Name, station.Kind, station.Placement, station.IsSimulated,
            station.ProductId, productName, product?.DefaultUnit, station.Capacity, contents);
    }
}
