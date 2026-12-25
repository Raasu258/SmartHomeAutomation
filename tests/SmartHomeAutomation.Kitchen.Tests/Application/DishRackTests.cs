using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class DishRackTests
{
    // Töpfe von links, Dosen von rechts. So bleibt möglichst lange Platz für einen ganzen Topf.
    [Fact]
    public void PotsFillFromTheLeft_BoxesFromTheRight()
    {
        List<(VesselKind Kind, int Place)> inside = [];

        Assert.Equal([6, 5, 1, 4, null, null], new[] { VesselKind.Box, VesselKind.Box, VesselKind.Pot, VesselKind.Box, VesselKind.Box, VesselKind.Pot }.Select(Put));

        int? Put(VesselKind kind)
        {
            var place = DishRack.FindPlace(kind, inside);
            if (place is { } p)
                inside.Add((kind, p));
            return place;
        }
    }

    [Fact]
    public void TwoPots_OrSixBoxes_FillTheRack()
    {
        Assert.Equal(4, DishRack.FindPlace(VesselKind.Pot, [(VesselKind.Pot, 1)]));
        Assert.Null(DishRack.FindPlace(VesselKind.Box, [(VesselKind.Pot, 1), (VesselKind.Pot, 4)]));
        Assert.Null(DishRack.FindPlace(VesselKind.Box, Enumerable.Range(1, 6).Select(i => (VesselKind.Box, i))));
    }
}
