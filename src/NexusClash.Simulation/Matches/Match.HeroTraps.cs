using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Traps (<see cref="LayTrap"/>): an <see cref="AbilityArea"/> without an end, which the first enemy Unit near it sets off. It lies on
/// when its Hero dies, and goes when its Side lays one too many or is Defeated.
/// </summary>
public sealed partial class Match
{
    private OrderRejection LayTrapAt(UnitState hero, DefinitionId ability, LayTrap trap, Vector3 point)
    {
        if (!IsExplored(hero.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!TrySampleNavMesh(point, 1.5f, out Vector3 ground))
        {
            return OrderRejection.DestinationUnreachable;
        }

        // The oldest comes first in the list.
        List<AbilityArea> laid = _abilityAreas.FindAll(area => area.Side == hero.Side && area.Ability == ability);
        for (int i = 0; i <= laid.Count - trap.MaxTraps; i++)
        {
            _abilityAreas.Remove(laid[i]);
        }

        AddArea(hero, ability, ground, ground, float.PositiveInfinity, readyAfter: trap.ArmSeconds);
        return OrderRejection.None;
    }

    private void SpringTrap(AbilityArea area, LayTrap trap)
    {
        UnitState? victim = null;
        float nearest = trap.Radius;
        foreach (UnitState unit in _units)
        {
            float distance = UnitEdgeDistance(unit, area.Position);
            if (unit.IsAlive && !unit.Forced.IsLeap && !MatchFormats.AreAllies(Settings.Format, unit.Side, area.Side)
                && (victim == null ? distance <= nearest : distance < nearest))
            {
                victim = unit;
                nearest = distance;
            }
        }

        if (victim == null)
        {
            return;
        }

        area.End();
        _tickEvents.Add(new AbilityBlast(_tick, area.Side, area.Position, area.Caster, area.Position, trap.Radius, IsKnownToTeam: true));
        DealDamage(victim.Id, trap.Damage, area.Caster, area.Side);
        if (victim.IsAlive)
        {
            GiveConditions(victim, trap.Conditions, area.Side);
        }
    }

    private void RemoveTrapsOf(SideId side) =>
        _abilityAreas.RemoveAll(area => area.Side == side && Definitions.GetAbility(area.Ability).Effect is LayTrap);
}
