using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What the match still asks the game's nodes while Robots (#16) and Fog of war (#21) live there.
/// The game's match controller implements it; a match without one sees no Robots, sees everywhere
/// and counts every assigned builder as at work.
/// </summary>
public interface IInterimNodeQueries
{
    /// <summary>True when a live Robot's circle, grown by <paramref name="padding"/>, touches the rectangle.</summary>
    bool AnyRobotIn(Vector3 center, float halfX, float halfZ, float padding);

    /// <summary>True when <paramref name="side"/> sees the whole footprint now.</summary>
    bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ);

    /// <summary>True when Robot <paramref name="robot"/> is in reach of <paramref name="site"/> and building it.</summary>
    bool IsActivelyBuilding(EntityId robot, EntityId site);
}
