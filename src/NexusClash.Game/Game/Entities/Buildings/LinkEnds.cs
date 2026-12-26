using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>Which hoist, balloon or pipe a building is an end of, for whoever sees it: a rival's view names no ends, so it goes by where they stand.</summary>
public static class LinkEnds
{
    private const float Close = 0.1f;

    /// <summary>The link that <paramref name="building"/> is an end of; null for none, and for one that isn't seen.</summary>
    public static LinkView? At(MatchController? match, BuildingView building)
    {
        System.ArgumentNullException.ThrowIfNull(building);
        foreach (LinkView link in match?.LastView?.Links ?? [])
        {
            if (System.Numerics.Vector3.DistanceSquared(link.From, building.Position) < Close || System.Numerics.Vector3.DistanceSquared(link.To, building.Position) < Close)
            {
                return link;
            }
        }

        return null;
    }
}
