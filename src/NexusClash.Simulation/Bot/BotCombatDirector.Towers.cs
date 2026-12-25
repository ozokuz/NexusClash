using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Sends one of the Reserve into each defensive building enemies threaten, where a crew speeds up its fire, and lets them out once it is calm.</summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>How long each crewed defensive building has seen no threat, in seconds.</summary>
    private readonly Dictionary<EntityId, float> _calmSeconds = new();

    private void CrewThreatenedTowers(BotWorld w, float deltaTime)
    {
        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        List<BuildingState> buildings = [.. w.Buildings]; // An Order to let a crew out lists the Side's buildings again.
        foreach (BuildingState building in buildings)
        {
            if (!building.IsOperational || !w.IsDefensive(building) || w.Match.Definitions.GetBuilding(building.Definition).Crew is not CrewRecord crew)
            {
                continue;
            }

            int inside = w.Match.CountInside(building.Id);
            if (IsThreatened(building, w.Tuning.LocalThreatRadius))
            {
                _calmSeconds.Remove(building.Id);
                if (!building.IsClosedToUnits && inside + w.Match.CountGoingToCrew(building.Id) == 0 && NearestReserveFor(w, building, crew) is UnitState defender
                    && w.ForUnit(MatchOrderKind.Crew, defender.Id, building.Id).Applied)
                {
                    _reserveUnits.Remove(defender.Id);
                }
            }
            else if (inside > 0)
            {
                float calm = _calmSeconds.GetValueOrDefault(building.Id) + deltaTime;
                _calmSeconds[building.Id] = calm;
                if (calm >= w.Tuning.ThreatClearGraceSeconds)
                {
                    w.ReleaseCrew(building, []);
                    _calmSeconds.Remove(building.Id);
                }
            }
        }
    }

    private bool IsThreatened(BuildingState building, float radius) => _visibleEnemyUnitsBuffer.Exists(enemy =>
        enemy.PicksTargets && BotWorld.HorizontalSqrDistance(enemy.Position, building.Position) <= radius * radius);

    private UnitState? NearestReserveFor(BotWorld w, BuildingState building, CrewRecord crew)
    {
        UnitState? nearest = null;
        float nearestSqr = float.MaxValue;
        foreach (EntityId id in _reserveUnits)
        {
            if (w.Unit(id) is { IsAlive: true } unit && crew.MemberOf(unit.Definition) != null
                && BotWorld.HorizontalSqrDistance(unit.Position, building.Position) is float sqr && sqr < nearestSqr)
            {
                nearest = unit;
                nearestSqr = sqr;
            }
        }

        return nearest;
    }
}
