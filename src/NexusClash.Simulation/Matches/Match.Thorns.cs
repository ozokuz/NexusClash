using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Buildings that prick whoever hits them from close by (<see cref="ThornsRecord"/>).</summary>
public sealed partial class Match
{
    /// <summary>Who was pricked in this tick. It is empty again before the tick ends, so it is no state.</summary>
    private readonly List<(EntityId Unit, int Damage)> _pricks = [];

    private void NotePrick(BuildingState building, EntityId by, int amount)
    {
        if (amount > 0 && Definitions.GetBuilding(building.Definition).Thorns is ThornsRecord thorns && _unitsById.TryGetValue(by, out UnitState? unit) && DistanceToEdge(building, unit.Position) <= thorns.Reach)
        {
            _pricks.Add((by, thorns.Damage));
        }
    }

    /// <summary>It hurts once everybody has struck: nobody dies in the middle of a blow.</summary>
    private void TickThorns()
    {
        foreach ((EntityId unit, int damage) in _pricks)
        {
            DealDamage(unit, damage, EntityId.None);
        }

        _pricks.Clear();
    }
}
