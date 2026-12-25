using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

internal static class StationAccess
{
    // Wie das Band zu dieser Station kommt. null = es gibt keins, oder sie braucht keins.
    public static BeltAccess? FindAccess(this IReadOnlyList<Station> stations, Station station)
    {
        if (!station.Kind.NeedsBelt() || stations.FirstOrDefault(s => s.Kind == StationKind.Transporter) is not { } belt)
            return null;
        var lifts = stations.Where(s => s.Kind == StationKind.Lift).Select(s => (s.Id, s.Placement));
        return BeltAccess.Find(station.Kind, station.Placement, belt.Placement, lifts);
    }

    // Über welche Herde diese Station mit Arm oder Greifer kommt.
    public static IEnumerable<Station> FindHobsInReach(this IReadOnlyList<Station> stations, Station station) =>
        stations.Where(s => s.Kind == StationKind.Hob && station.Kind switch
        {
            StationKind.Gripper => GripperRail.Reaches(station.Placement, s.Placement),
            StationKind.Drain => DrainArm.Reaches(station.Placement, s.Placement),
            _ => SwingArm.Reaches(station.Placement, s.Placement)
        });

    // Der Aufzug, über den es zu dieser Station geht. null = sie steht direkt am Band
    public static Station? FindLift(this IReadOnlyList<Station> stations, Station station) =>
        stations.FindAccess(station)?.LiftId is { } id ? stations.First(s => s.Id == id) : null;
}
