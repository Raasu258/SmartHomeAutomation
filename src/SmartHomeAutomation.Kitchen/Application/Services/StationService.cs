using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class StationService(
    KitchenDbContext db, IProductCatalog catalog, IStationGateway gateway, IKitchenRunner runner, KitchenClock clock) : IStationService
{
    private const int BoxesInNewStorage = 3;

    public async Task<KitchenLiveDto> GetLiveAsync(CancellationToken ct = default)
    {
        var stations = (await LoadAsync(ct))
            .Select(s => new LiveStationDto(s, s.Kind.IsDevice(), Translate(gateway.GetState(s.Id))))
            .ToList();
        return new KitchenLiveDto(gateway.IsConnected, clock.Speed, stations, await LoadVesselsAsync(ct), runner.Current);
    }

    public async Task<KitchenLayout> GetLayoutAsync(CancellationToken ct = default)
    {
        var stations = (await LoadAsync(ct))
            .Select(s => new LayoutStation(s.Id, s.Name, s.Kind, s.IsSimulated, s.Placement, s.Unit, s.Capacity, s.Drive,
                s.ControllerId, s.ControllerId is null ? null : s.Wires.ToDictionary(w => w.Signal, w => w.Pin)))
            .ToList();
        return new KitchenLayout(clock.Speed, stations);
    }

    public async Task<StationDto> CreateAsync(StationRequest request, CancellationToken ct = default)
    {
        EnsureNotCooking();
        await EnsureDosableAsync(request.ProductId, ct);

        var station = new Station(
            request.Name ?? StationNames.DefaultFor(request.Kind), request.Kind, request.Placement, request.IsSimulated, request.ProductId, request.Capacity, request.Drive);
        await FillWithVesselsAsync(station, ct);
        db.Stations.Add(station);
        await SaveAsync(station, ct);
        return await ToDtoAsync(station.Id, ct);
    }

    public async Task<StationDto?> UpdateAsync(Guid id, StationRequest request, CancellationToken ct = default)
    {
        EnsureNotCooking();
        var station = await db.Stations.WithParts().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (station is null)
            return null;
        if (station.Kind != request.Kind)
            throw new ArgumentException(T($"'{station.DisplayName}' bleibt {station.Kind}. Für eine andere Art löschen und neu anlegen."));
        if (station.ProductId != request.ProductId)
            await EnsureDosableAsync(request.ProductId, ct);

        station.Change(request.Name ?? station.Name, request.Placement, request.IsSimulated, request.ProductId, request.Capacity, request.Drive);
        foreach (var attached in await db.Stations.Where(s => s.Wires.Any(w => w.ControllerId == id)).ToListAsync(ct))
            attached.Follow(station);
        await SaveAsync(station, ct);
        return await ToDtoAsync(station.Id, ct);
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

    public async Task<StationDto?> DockAsync(Guid id, CancellationToken ct = default)
    {
        EnsureNotCooking();
        var stations = await db.Stations.OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        if (stations.FirstOrDefault(s => s.Id == id) is not { } station)
            return null;
        if (!station.Kind.NeedsBelt())
            throw new ConflictException(T($"'{station.DisplayName}' braucht kein Band."));
        if (stations.FirstOrDefault(s => s.Kind == StationKind.Transporter) is not { } belt)
            throw new ConflictException(T("In der Küche gibt es noch kein Band."));

        var others = stations.Where(s => s != station).ToList();
        Placement? place;
        if (!station.Kind.HandsOver() || BeltAccess.IsLevel(station.Placement, belt.Placement))
        {
            place = BeltDock.Find(station.Placement, belt.Placement, others, station.Kind);
        }
        else
        {
            var lifts = others.Where(s => s.Kind == StationKind.Lift && stations.FindAccess(s)!.IsConnected).ToList();
            if (lifts.Count == 0)
                throw new ConflictException(T($"'{station.DisplayName}' ist nicht auf Höhe des Bands. Erst einen Aufzug ans Band stellen."));
            place = lifts.Select(l => BeltDock.FindBeside(station.Placement, l.Placement, others, station.Kind)).FirstOrDefault(p => p is not null);
        }
        if (place is null)
            throw new ConflictException(T($"Am Band ist kein Platz mehr frei für '{station.DisplayName}'."));
        station.MoveTo(place);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(station.Id, ct);
    }

    public async Task CreateDefaultAsync(IReadOnlyDictionary<string, Guid> productIds, bool replace = false, CancellationToken ct = default)
    {
        EnsureNotCooking();
        var existing = await db.Stations.WithParts().ToListAsync(ct);   // mit Töpfen und Dosen, ihre Nummern werden gleich neu vergeben
        if (existing.Count > 0 && !replace)
            throw new ConflictException(T("In der Küche steht schon etwas."));

        db.Stations.RemoveRange(existing);   // zusammen mit dem Neuen gespeichert: Geht etwas schief, bleibt die alte Küche
        db.Stations.AddRange(DefaultKitchen.Build(productIds));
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
            StationAction.CutWater or StationAction.Leak => station.IsSimulated && station.Kind.IsOnMains(),
            StationAction.Clog => station.IsSimulated && station.Kind == StationKind.Drain,
            _ => false   // Arbeit verteilt nur der KitchenRunner
        };
        if (!allowed)
            throw new ConflictException(T($"'{station.DisplayName}' kann das nicht: {action}."));
        if (gateway.GetState(id) is null)
            throw new ConflictException(T($"'{station.DisplayName}' meldet sich nicht."));

        await gateway.SendAsync(id, StationCommand.New(action), ct);
        return true;
    }

    public async Task<StationTestDto?> TestAsync(Guid id, TestStationRequest request, CancellationToken ct = default)
    {
        EnumGuard.ThrowIfUndefined(request.Part);
        if (request.Seconds is < 1 or > StationTest.MaxSeconds)
            throw new ArgumentException(T($"Die Dauer muss zwischen 1 und {StationTest.MaxSeconds} Sekunden liegen."));
        var station = await db.Stations.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);
        if (station is null)
            return null;
        if (!Wiring.TestablePartsOf(station.Kind).Contains(request.Part))
            throw new ConflictException(T($"'{station.DisplayName}' kann das nicht: {request.Part}."));
        if (gateway.GetState(id) is null)
            throw new ConflictException(T($"'{station.DisplayName}' meldet sich nicht."));

        var command = StationCommand.New(StationAction.Test, seconds: request.Seconds, part: request.Part);
        var result = await runner.TestAsync(id, command, ct);
        return new StationTestDto(result.Succeeded, result.Error is { } error ? T(error) : null, StationTopics.Command(id),
            JsonSerializer.Serialize(command, StationTopics.Json), JsonSerializer.Serialize(result, StationTopics.Json));
    }

    public async Task ChangeSpeedAsync(int speed, CancellationToken ct = default)
    {
        // Ein echter Herd kocht nicht schneller, nur die Steuerung würde zu früh weitermachen.
        var stations = await db.Stations.AsNoTracking().ToListAsync(ct);
        if (speed != 1 && stations.FirstOrDefault(s => s.Kind.IsDevice() && !s.IsSimulated) is { } real)
            throw new ConflictException(T($"Kein Zeitraffer mit echten Geräten: '{real.DisplayName}' ist nicht simuliert."));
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

    // Ein neuer Schrank ohne Dosen könnte nichts herausgeben.
    private async Task FillWithVesselsAsync(Station station, CancellationToken ct)
    {
        var isForPots = station.Kind == StationKind.PotStorage;
        if (!isForPots && !station.Kind.IsStorage())
            return;
        var kind = isForPots ? VesselKind.Pot : VesselKind.Box;
        var count = isForPots ? station.CountPlaces(isFrozen: false)!.Value : Math.Min(BoxesInNewStorage, station.CountPlaces(isFrozen: false)!.Value);
        var number = await db.NextVesselNumberAsync(kind, ct);
        for (var i = 0; i < count; i++)
            station.AddVessel(kind, number + i);
    }

    private async Task<IReadOnlyList<VesselDto>> LoadVesselsAsync(CancellationToken ct)
    {
        var vessels = await db.Vessels.AsNoTracking().OrderBy(v => v.Kind).ThenBy(v => v.Number).ToListAsync(ct);
        var products = await catalog.GetByIdsAsync(vessels.SelectMany(v => v.Contents), ct);
        return vessels.Select(v => new VesselDto(v.Id, v.Kind, v.Number, v.StationId, v.Slot, v.Soil,
            v.Contents.Select(id => RecipeMappings.NameOf(id, products)).ToList(), v.UsedAt)).ToList();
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
        var stations = await db.Stations.AsNoTracking().WithParts().OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        var products = await catalog.GetByIdsAsync(stations.SelectMany(ProductsIn), ct);
        var usedPins = stations.SelectMany(s => s.Wires).ToLookup(w => w.ControllerId, w => w.Pin);
        return stations.Select(s => ToDto(s, products, stations, usedPins)).ToList();
    }

    // Alle laden, weil im Dto auch steht, wie die Station zu den anderen steht. Es sind nur ein paar Dutzend.
    private async Task<StationDto> ToDtoAsync(Guid id, CancellationToken ct) => (await LoadAsync(ct)).First(s => s.Id == id);

    private static IEnumerable<Guid> ProductsIn(Station station) =>
        station.Contents.Select(i => i.ProductId).Concat(station.ProductId is { } id ? [id] : []);

    private static StationDto ToDto(Station station, IReadOnlyDictionary<Guid, ProductDto> products, IReadOnlyList<Station> stations,
        ILookup<Guid, int> usedPins)
    {
        var product = station.ProductId is { } id ? products.GetValueOrDefault(id) : null;
        var productName = station.ProductId is { } known ? RecipeMappings.NameOf(known, products) : null;
        var contents = station.Contents
            .Select(i => new StoredItemDto(
                i.ProductId, RecipeMappings.NameOf(i.ProductId, products), products.GetValueOrDefault(i.ProductId)?.DefaultUnit, i.Amount, i.IsFrozen, i.Slot, i.IsOut))
            .OrderBy(i => i.ProductName)
            .ToList();
        var wires = station.Wires
            .OrderBy(w => w.Signal)
            .Select(w => new WireDto(w.Signal, Wiring.ModeOf(w.Signal), w.Pin,
                Esp32.PinsFor(Wiring.ModeOf(w.Signal)).Except(usedPins[w.ControllerId]).Order().ToList()))
            .ToList();
        return new StationDto(station.Id, station.NameOf(products), station.Name, station.Kind, station.Placement, station.IsSimulated,
            station.ProductId, productName, product?.DefaultUnit, station.Capacity, contents,
            stations.FindAccess(station), station.Drive, station.MaxLoadKg, station.ControllerId, wires,
            station.CountPlaces(isFrozen: false), station.FindShelf(isFrozen: false),
            station.Kind == StationKind.FridgeFreezer ? station.FindShelf(isFrozen: true) : null,
            station.Kind.HasArm() || station.Kind is StationKind.Gripper or StationKind.Drain ? stations.FindHobsInReach(station).Any() : null,
            Wiring.TestablePartsOf(station.Kind));
    }
}
