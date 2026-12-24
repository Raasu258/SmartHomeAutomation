using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class BeltDockTests
{
    private static readonly Placement Belt = new(0, 0.9, 0, 0, Width: 2, Height: 0.05, Depth: 0.2);
    private static readonly Placement Device = new(0.5, 0.9, -3, 0, Width: 0.4, Height: 0.6, Depth: 0.4);

    // Aus dem Raum ans Band: gleiche Stelle entlang des Bands, Vorderseite (+Z) zum Band.
    [Fact]
    public void DistantStation_MovesNextToTheBelt() =>
        Assert.Equal(Device with { Z = -0.31 }, BeltDock.Find(Device, Belt, []));

    [Fact]
    public void FromTheOtherSide_ItTurnsAround() =>
        Assert.Equal(Device with { Z = 0.31, Rotation = 180 }, BeltDock.Find(Device with { Z = 3 }, Belt, []));

    // Das Band ist um 90° gedreht, läuft also von vorne nach hinten.
    [Fact]
    public void TurnedBelt_IsUnderstood()
    {
        var place = BeltDock.Find(Device with { X = 3, Z = 0.5 }, Belt with { Rotation = 90 }, [])!;

        Assert.Equal((0.31, 0.5, 270), (place.X, place.Z, place.Rotation));
    }

    [Fact]
    public void OccupiedPlace_IsAvoided_ButAboveItIsFree()
    {
        var neighbour = new Station("Herd", StationKind.Hob, Device with { Z = -0.31 });

        var place = BeltDock.Find(Device, Belt, [neighbour])!;
        Assert.True(Math.Abs(place.X - 0.5) >= 0.39, $"{place.X}");

        var wallCupboard = Device with { Y = 1.7 };
        Assert.Equal(0.5, BeltDock.Find(wallCupboard, Belt, [neighbour])!.X);
    }

    [Fact]
    public void NoFreePlace_IsNull()
    {
        var wideCounter = new Station("Klotz", StationKind.Counter, new Placement(0, 0, 0, 0, 10, 3, 10));

        Assert.Null(BeltDock.Find(Device, Belt, [wideCounter]));
    }
}
