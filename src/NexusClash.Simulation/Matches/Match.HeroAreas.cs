using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Abilities that work on a patch of ground for a while. A storm hurts the enemies inside it at each
/// pulse, after every Side's phase. A portal's mouth takes any Unit whose Move or Attack-move ends in
/// it, once it gets there, and puts it down beside the other mouth: walking past one does nothing.
/// </summary>
public sealed partial class Match
{
    private const int PortalExitSteps = 12;
    private const int PortalExitRings = 4;
    private const float PortalExitFirstRing = 1.2f;
    private const float PortalExitRingStep = 0.7f;

    private readonly List<AbilityArea> _abilityAreas = new();

    /// <summary>The storms and portals now, in the order they were cast.</summary>
    public IReadOnlyList<AbilityArea> AbilityAreas => _abilityAreas;

    private void AddArea(UnitState hero, DefinitionId ability, Vector3 position, Vector3 exit, float seconds) =>
        _abilityAreas.Add(new AbilityArea(AllocateId(), hero.Side, hero.Id, ability, position, exit, seconds));

    private OrderRejection OpenPortals(UnitState hero, DefinitionId ability, PortalPair portal, Vector3 point)
    {
        if (!IsExplored(hero.Side, point))
        {
            return OrderRejection.TargetNotVisible;
        }

        if (!TrySampleNavMesh(point, 1.5f, out Vector3 far) || !TrySampleNavMesh(hero.Position, 1.5f, out Vector3 near))
        {
            return OrderRejection.DestinationUnreachable;
        }

        AddArea(hero, ability, near, far, portal.Seconds);
        AddArea(hero, ability, far, near, portal.Seconds);
        return OrderRejection.None;
    }

    private void TickAbilityAreas()
    {
        foreach (AbilityArea area in _abilityAreas)
        {
            var storm = Definitions.GetAbility(area.Ability).Effect as DamageStorm;
            if (area.Advance(TickRate.TickSeconds, storm?.PulseSeconds ?? float.MaxValue) && storm != null)
            {
                HurtEnemiesIn(area, storm);
            }
        }

        // A hair of slack, so float drift in the countdown adds no pulse.
        _abilityAreas.RemoveAll(static area => area.SecondsLeft <= 1e-3f);
    }

    private void HurtEnemiesIn(AbilityArea area, DamageStorm storm)
    {
        List<EntityId> inside = [];
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !MatchFormats.AreAllies(Settings.Format, unit.Side, area.Side) && UnitEdgeDistance(unit, area.Position) <= storm.Radius)
            {
                inside.Add(unit.Id);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && !MatchFormats.AreAllies(Settings.Format, building.Side, area.Side) && DistanceToEdge(building, area.Position) <= storm.Radius)
            {
                inside.Add(building.Id);
            }
        }

        foreach (EntityId target in inside)
        {
            DealDamage(target, storm.Damage, area.Caster);
        }
    }

    /// <summary>The portal mouth at <paramref name="point"/> that <paramref name="side"/> sees; null when there is none.</summary>
    private AbilityArea? PortalAt(SideId side, Vector3 point)
    {
        foreach (AbilityArea area in _abilityAreas)
        {
            if (Definitions.GetAbility(area.Ability).Effect is PortalPair portal && UnitMover.FlatDistance(area.Position, point) <= portal.Radius
                && Fog.IsVisible(side, area.Position))
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>In the order the portals opened, then entity-id order: takes the Units that reached the mouth they were sent into through to the other one.</summary>
    private void PassThroughPortals()
    {
        foreach (AbilityArea area in _abilityAreas)
        {
            if (Definitions.GetAbility(area.Ability).Effect is not PortalPair portal)
            {
                continue;
            }

            foreach (UnitState unit in _units)
            {
                if (unit.IsAlive && IsOnMoveOrder(unit)
                    && UnitMover.FlatDistance(unit.Mover.Destination, area.Position) <= portal.Radius
                    && UnitMover.FlatDistance(unit.Position, area.Position) <= portal.Radius + unit.CollisionRadius)
                {
                    unit.Mover.Stop(this);
                    unit.Weapon?.ClearOrder();
                    unit.Position = PortalExit(unit, area.Exit);
                }
            }
        }
    }

    /// <summary>True while <paramref name="unit"/> walks for a Move or an Attack-move, and nothing else.</summary>
    private static bool IsOnMoveOrder(UnitState unit) =>
        unit.Mover.IsMoving && !unit.Mover.IsSteppingAside && !unit.IsWorking
        && unit.Weapon is null or { Order: CombatOrder.Idle or CombatOrder.Moving or CombatOrder.AttackMoving };

    /// <summary>The nearest free place round <paramref name="exit"/> with open ground to it; the exit itself when all are taken.</summary>
    private Vector3 PortalExit(UnitState unit, Vector3 exit)
    {
        for (int ring = 0; ring < PortalExitRings; ring++)
        {
            float radius = PortalExitFirstRing + (ring * PortalExitRingStep);
            for (int i = 0; i < PortalExitSteps; i++)
            {
                Vector3 candidate = exit + (Heading(i, PortalExitSteps) * radius);
                if (TrySampleNavMesh(candidate, 0.3f, out Vector3 sampled) && Pathfinder.IsStraightWalkable(exit, sampled)
                    && !IsCrowdedByUnits(sampled, 2f * RadiusOf(unit)))
                {
                    return sampled with { Y = GroundHeightAt(sampled) };
                }
            }
        }

        return exit with { Y = GroundHeightAt(exit) };
    }

    private void WalkAbilityAreas(IStateWalker walker)
    {
        int count = _abilityAreas.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _abilityAreas.Clear();
            for (int i = 0; i < count; i++)
            {
                _abilityAreas.Add(new AbilityArea());
            }
        }

        foreach (AbilityArea area in _abilityAreas)
        {
            area.Walk(walker);
        }
    }
}
