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

    /// <summary>True when <paramref name="side"/> sees Robot or building <paramref name="entity"/> now (idle and Turret targeting).</summary>
    bool IsVisibleTo(SideId side, EntityId entity);

    /// <summary>Shows <paramref name="entity"/> (a High-ground shooter) to <paramref name="side"/> for <paramref name="seconds"/>.</summary>
    void Reveal(SideId side, EntityId entity, float seconds);

    /// <summary>True when Deposit <paramref name="deposit"/> is shown, so Workers may pick it.</summary>
    bool IsDepositVisible(EntityId deposit);
}
