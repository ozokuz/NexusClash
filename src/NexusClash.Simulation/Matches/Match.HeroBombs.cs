using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Hero throws or rolls that goes off later (<see cref="AbilityArea"/>): a <see cref="StickyBomb"/> goes wherever its Unit goes,
/// into a building too, and a <see cref="RollingBarrel"/> rolls on until something is in its way.
/// </summary>
public sealed partial class Match
{
    private void TickStickyBomb(AbilityArea area, StickyBomb bomb)
    {
        UnitState? carrier = CarrierOf(area);
        if (carrier == null)
        {
            area.Drop();
        }
        else
        {
            area.MoveTo(carrier.Position);
        }

        if (!IsOver(area))
        {
            return;
        }

        List<EntityId> near = EnemiesNear(area.Side, area.Position, bomb.BlastRadius);
        near.Remove(area.Carrier);
        _tickEvents.Add(new AbilityBlast(_tick, area.Side, area.Position, area.Caster, area.Position, bomb.BlastRadius, IsKnownToTeam: false));
        if (carrier is { Inside.IsNone: true })
        {
            DealDamage(carrier.Id, bomb.Damage, area.Caster, area.Side);
        }
        else if (carrier != null)
        {
            DamageUnitInside(carrier, bomb.Damage, area.Caster, area.Side);
        }

        HurtAll(near, bomb.NearDamage, area.Caster, area.Side);
    }

    /// <summary>The live Unit <paramref name="area"/> sticks to, on the ground or inside a building; null without one.</summary>
    internal UnitState? CarrierOf(AbilityArea area)
    {
        if (area.Carrier.IsNone)
        {
            return null;
        }

        if (_unitsById.TryGetValue(area.Carrier, out UnitState? unit))
        {
            return unit.IsAlive ? unit : null;
        }

        return _unitsInside.Find(inside => inside.Id == area.Carrier && inside.IsAlive);
    }

    private void StartBarrel(UnitState hero, DefinitionId ability, RollingBarrel barrel, ref Vector3 point)
    {
        FaceUnit(hero.Id, point);
        Vector3 heading = new((float)SimMath.Sin(hero.Yaw), 0f, (float)SimMath.Cos(hero.Yaw));
        point = hero.Position + (heading * barrel.Length);
        point.Y = GroundHeightAt(point);
        AddArea(hero, ability, hero.Position, point, barrel.Length / barrel.Speed);
    }

    private void RollBarrel(AbilityArea area, RollingBarrel barrel)
    {
        Vector3 from = area.Position;
        float left = UnitMover.FlatDistance(from, area.Exit);
        float step = barrel.Speed * TickRate.TickSeconds;
        Vector3 to = left <= step ? area.Exit : Vector3.Lerp(from, area.Exit, step / left);
        to.Y = GroundHeightAt(to);
        bool isBlocked = IsBarrelBlocked(from, to, barrel.Radius);
        if (!isBlocked)
        {
            area.MoveTo(to);
        }

        if (isBlocked || TouchesEnemy(area.Side, to, barrel.Radius))
        {
            BlowUp(area.Side, area.Caster, area.Position, area.Position, barrel.BlastRadius, barrel.Damage);
            area.End();
        }
    }

    /// <summary>True when a barrel can't roll from <paramref name="from"/> to <paramref name="to"/>: a Cliff, the edge of the Map, an Obstacle, a building, a Deposit or a wall is there.</summary>
    private bool IsBarrelBlocked(Vector3 from, Vector3 to, float radius) =>
        LeadsOverCliff(from, to) || !IsBodyClear(to, radius) || OverlapsStaticObstacle(to, radius, radius)
        || (Map?.Terrain is MapTerrain terrain && !(terrain.TryWorldToCell(to, out int x, out int z) && terrain.IsInside(x, z)));

    /// <summary>Where a barrel rolling from <paramref name="from"/> to <paramref name="to"/> comes to a stop when no Unit is in its way.</summary>
    internal Vector3 EndOfBarrelWay(Vector3 from, Vector3 to, float radius)
    {
        int steps = SimMath.Max(1, (int)SimMath.Ceiling(UnitMover.FlatDistance(from, to) / radius));
        Vector3 at = from;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 next = Vector3.Lerp(from, to, i / (float)steps);
            if (IsBarrelBlocked(at, next, radius))
            {
                break;
            }

            at = next;
        }

        return at;
    }

    private bool TouchesEnemy(SideId side, Vector3 at, float radius)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !MatchFormats.AreAllies(Settings.Format, unit.Side, side) && UnitEdgeDistance(unit, at) <= radius)
            {
                return true;
            }
        }

        return false;
    }
}
