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
}
