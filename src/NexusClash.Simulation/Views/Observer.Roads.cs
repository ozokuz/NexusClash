using System.Linq;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Roads as a viewer knows them: as its Team last saw each cell, with what its Team has planned. A Spectator sees all of it.</summary>
public static partial class Observer
{
    private static RoadsView? RoadsFor(Match match, SideId? viewer)
    {
        if (match.Roads is not Roads.RoadNetwork roads)
        {
            return null;
        }

        SideId[] planners = [.. MatchFormats.Sides(match.Settings.Format).Where(side => IsTeam(match, viewer, side))];
        int? team = viewer is SideId side && match.Fog.Enabled ? match.Fog.TeamOf(side).Team.Index : null;
        return roads.ViewFor(team, planners, key: viewer is SideId seat ? match.TeamOf(seat).Index : -1);
    }
}
