using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class StationTests
{
    private static readonly Placement Somewhere = new(1, 0.9, 0, 0, 0.3, 0.7, 0.4);

    [Fact]
    public void Doser_NeedsAProductAndACapacity()
    {
        Assert.Throws<ArgumentException>(() => new Station("Nudeln", StationKind.Doser, Somewhere, capacity: 500));
        Assert.Throws<ArgumentException>(() => new Station("Nudeln", StationKind.Doser, Somewhere, productId: Guid.NewGuid()));
    }

    // Kommt aus der Leitung, also gibt es nichts, was leer werden könnte.
    [Fact]
    public void Water_NeedsAProductButHasNoCapacity()
    {
        Assert.Throws<ArgumentException>(() => new Station("Wasser", StationKind.Water, Somewhere));
        Assert.Throws<ArgumentException>(() => new Station("Wasser", StationKind.Water, Somewhere, productId: Guid.NewGuid(), capacity: 500));
    }

    [Fact]
    public void Hob_HasNeitherProductNorCapacity()
    {
        Assert.Throws<ArgumentException>(() => new Station("Herd", StationKind.Hob, Somewhere, productId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => new Station("Herd", StationKind.Hob, Somewhere, capacity: 100));
    }

    [Fact]
    public void UndefinedKind_IsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Station("?", (StationKind)99, Somewhere));

    [Theory]
    [InlineData(500, 0.3)]
    [InlineData(double.NaN, 0.3)]
    [InlineData(0, 0)]
    [InlineData(0, double.PositiveInfinity)]
    public void ImpossiblePlacement_IsRejected(double x, double width) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Station("Herd", StationKind.Hob, Somewhere with { X = x, Width = width }));

    [Theory]
    [InlineData(-90, 270)]
    [InlineData(360, 0)]
    [InlineData(450, 90)]
    public void Rotation_IsNormalized(int rotation, int expected) =>
        Assert.Equal(expected, new Station("Herd", StationKind.Hob, Somewhere with { Rotation = rotation }).Placement.Rotation);

    [Fact]
    public void OnlyTheBeltHasAMotor_AndKeepsItWhenNobodyChangesIt()
    {
        var belt = new Station("Band", StationKind.Transporter, Somewhere);
        Assert.Equal(MotorDrive.Default, belt.Drive);

        belt.Change("Band", Somewhere, true, null, null, new MotorDrive(5, 0.15));
        belt.Change("Förderband", Somewhere, true, null, null);

        Assert.Equal(new MotorDrive(5, 0.15), belt.Drive);
        Assert.Throws<ArgumentException>(() => new Station("Herd", StationKind.Hob, Somewhere, drive: MotorDrive.Default));
    }

    [Theory]
    [InlineData(0, 0.2)]
    [InlineData(double.NaN, 0.2)]
    [InlineData(1, 5)]
    public void ImpossibleMotor_IsRejected(double torque, double maxSpeed) =>
        Assert.Throws<ArgumentException>(() => new Station("Band", StationKind.Transporter, Somewhere, drive: new MotorDrive(torque, maxSpeed)));

    // Eine Arbeitsplatte hat keine Steuerung, die jemand simulieren könnte.
    [Fact]
    public void Furniture_IsNeverSimulated() =>
        Assert.False(new Station("Arbeitsplatte", StationKind.Counter, Somewhere, isSimulated: true).IsSimulated);

    // Nur die Kombi hat zwei Fächer, überall sonst steht es fest.
    [Theory]
    [InlineData(StationKind.FridgeFreezer, true)]
    [InlineData(StationKind.Fridge, false)]
    [InlineData(StationKind.Cupboard, false)]
    public void OnlyWhereThereIsAFreezer_ThingsAreFrozen(StationKind kind, bool expected)
    {
        var (storage, peas) = (new Station("Schrank", kind, Somewhere), Guid.NewGuid());

        storage.Store(peas, 500, isFrozen: true);
        storage.Store(peas, 400);   // nur die Menge ändert sich

        Assert.Equal((expected, 400), (storage.IsFrozen(peas), storage.AmountOf(peas)));
    }

    // Das Fach bleibt, auch wenn sich die Menge ändert oder daneben etwas wegkommt.
    [Fact]
    public void EveryProduct_KeepsItsCompartment_UntilTheStorageIsFull()
    {
        var cupboard = new Station("Schrank", StationKind.Cupboard, Somewhere with { Width = 0.4, Height = 0.4 });
        var places = cupboard.CountPlaces(isFrozen: false)!.Value;
        var products = Enumerable.Range(0, places).Select(_ => Guid.NewGuid()).ToList();
        foreach (var product in products)
            cupboard.Store(product, 100);

        Assert.Equal(Enumerable.Range(1, places), products.Select(p => cupboard.SlotOf(p)!.Value));
        Assert.Throws<ConflictException>(() => cupboard.Store(Guid.NewGuid(), 100));

        cupboard.Store(products[1], 0);
        cupboard.Store(products[2], 50);
        var newcomer = Guid.NewGuid();
        cupboard.Store(newcomer, 100);
        Assert.Equal((3, 2), (cupboard.SlotOf(products[2]), cupboard.SlotOf(newcomer)));
    }

    // Dosen und Zutaten teilen sich die Schiene. Bei der Kombi stehen Dosen nur im Kühlteil.
    [Fact]
    public void Boxes_TakeCompartments_LikeIngredients()
    {
        var combi = new Station("Kombi", StationKind.FridgeFreezer, Somewhere with { Width = 0.6, Height = 1.9 });

        Assert.Equal((1, 2), (combi.AddVessel(VesselKind.Box, 1).Slot, combi.AddVessel(VesselKind.Box, 2).Slot));
        var (milk, peas) = (Guid.NewGuid(), Guid.NewGuid());
        combi.Store(milk, 500);
        combi.Store(peas, 500, isFrozen: true);

        Assert.Equal((3, 1), (combi.SlotOf(milk), combi.SlotOf(peas)));
        Assert.Equal(5, combi.FreeSlots(alsoUsed: [1, 2, 4]).First());
        Assert.Throws<ConflictException>(() => combi.AddVessel(VesselKind.Pot, 1));

        var freezer = new Station("Truhe", StationKind.Freezer, Somewhere);
        freezer.AddVessel(VesselKind.Box, 1);
        freezer.Store(peas, 500);
        Assert.Equal((2, 3), (freezer.SlotOf(peas), freezer.FreeSlots([1]).First()));
    }

    [Fact]
    public void Storage_KnowsTheNewestAmount_AndZeroTakesItOut()
    {
        var (fridge, milk) = (new Station("Kühlschrank", StationKind.Fridge, Somewhere), Guid.NewGuid());

        fridge.Store(milk, 1000);
        fridge.Store(milk, 400);
        Assert.Equal(400, fridge.AmountOf(milk));
        Assert.Throws<ArgumentOutOfRangeException>(() => fridge.Store(milk, -1));

        fridge.Store(milk, 0);
        Assert.Empty(fridge.Contents);
        Assert.Throws<InvalidOperationException>(() => new Station("Herd", StationKind.Hob, Somewhere).Store(milk, 1));
    }
}
