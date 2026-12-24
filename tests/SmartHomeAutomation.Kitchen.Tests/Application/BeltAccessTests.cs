using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class BeltAccessTests
{
    private static readonly Placement Belt = new(0, 0.9, 0, 0, Width: 2, Height: 0.05, Depth: 0.2);
    private static readonly Placement Shaft = new(-1.17, 0, 0, 0, Width: 0.32, Height: 2.3, Depth: 0.4);   // links am Ende des Bands
    private static readonly Guid LiftId = Guid.NewGuid();

    [Theory]
    [InlineData(StationKind.Fridge, 0, 1.9, BeltAccessKind.Direct)]        // reicht vom Boden bis über das Band
    [InlineData(StationKind.Cupboard, 1.7, 0.6, BeltAccessKind.NeedsLift)]
    [InlineData(StationKind.Freezer, 0, 0.8, BeltAccessKind.NeedsLift)]    // zu niedrig
    [InlineData(StationKind.PotStorage, 0, 0.86, BeltAccessKind.NeedsLift)]   // unter der Arbeitsplatte
    [InlineData(StationKind.Hob, 0.9, 0.04, BeltAccessKind.Direct)]        // auf Arbeitsplätze wird geschoben, da zählt nur die Nähe
    public void Height_DecidesWhetherAStorageNeedsALift(StationKind kind, double y, double height, BeltAccessKind expected) =>
        Assert.Equal(expected, BeltAccess.Find(kind, new Placement(0.5, y, -0.3, 0, 0.6, height, 0.4), Belt, []).Kind);

    [Theory]
    [InlineData(-0.6, 1.7, BeltAccessKind.ViaLift)]
    [InlineData(-0.6, 2.4, BeltAccessKind.NeedsLift)]    // höher als der Schacht
    [InlineData(0.4, 1.7, BeltAccessKind.NeedsLift)]     // 1 m Lücke dazwischen
    public void Lift_ConnectsOnlyWhatIsRightBesideIt(double x, double y, BeltAccessKind expected)
    {
        var access = BeltAccess.Find(StationKind.Cupboard, new Placement(x, y, 0, 0, 0.8, 0.6, 0.35), Belt, [(LiftId, Shaft)]);

        Assert.Equal(expected, access.Kind);
        Assert.Equal(expected == BeltAccessKind.ViaLift ? LiftId : null, access.LiftId);
    }

    [Fact]
    public void LiftFarFromTheBelt_ConnectsNothing() =>
        Assert.False(BeltAccess.Find(StationKind.Cupboard, new Placement(-4.4, 1.7, 0, 0, 0.8, 0.6, 0.35), Belt,
            [(LiftId, Shaft with { X = -5 })]).IsConnected);

    [Fact]
    public void Dock_PutsACupboardBesideTheLift_OnTheFreeSide()
    {
        var cupboard = new Placement(3, 1.7, 0, 0, 0.8, 0.6, 0.35);
        var right = BeltDock.FindBeside(cupboard, Shaft, [])!;
        Assert.Equal((-0.6, 1.7), (right.X, right.Y));

        var blocker = new Station("Regal", StationKind.Cupboard, right);
        var left = BeltDock.FindBeside(cupboard, Shaft, [blocker])!;
        Assert.True(left.X < Shaft.X);
        Assert.Equal(BeltAccessKind.ViaLift, BeltAccess.Find(StationKind.Cupboard, left, Belt, [(LiftId, Shaft)]).Kind);

        Assert.Null(BeltDock.FindBeside(cupboard with { Y = 2.4 }, Shaft, []));
    }
}
