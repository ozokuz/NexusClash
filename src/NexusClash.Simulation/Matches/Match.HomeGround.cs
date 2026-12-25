using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Home ground (<see cref="HomeGroundRecord"/>): a Unit that fights better near its Side's buildings. It is found from where
/// they stand each time it is asked for, so nothing of it is kept.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="unit"/> gets from its home ground now; null when it has no such rule or no finished building of its Side is near.</summary>
    internal HomeGroundRecord? HomeGroundOf(UnitState unit)
    {
        if (Definitions.GetUnit(unit.Definition).HomeGround is not HomeGroundRecord home)
        {
            return null;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && DistanceToEdge(building, unit.Position) <= home.Radius)
            {
                return home;
            }
        }

        return null;
    }

    /// <summary>The factor home ground puts on damage to <paramref name="target"/>; exactly 1 for a building.</summary>
    private float HomeDamageFactorOf(EntityId target) =>
        _unitsById.TryGetValue(target, out UnitState? unit) ? HomeGroundOf(unit)?.DamageTakenFactor ?? 1f : 1f;
}
