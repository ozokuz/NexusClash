using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What the match still asks the game while Fog of war lives there (#21). The game's match
/// controller implements it; a match without one sees everywhere.
/// </summary>
public interface IInterimNodeQueries
{
    /// <summary>True when <paramref name="side"/> sees the whole footprint now.</summary>
    bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ);

    /// <summary>True when <paramref name="side"/> may target Robot or building <paramref name="target"/> (it is not hidden by fog).</summary>
    bool CanTarget(SideId side, EntityId target);

    /// <summary>True when Deposit <paramref name="deposit"/> is shown, so Workers may pick it.</summary>
    bool IsDepositVisible(EntityId deposit);
}
