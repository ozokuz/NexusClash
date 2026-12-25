using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Hero standing as a wall (<see cref="StandAsWall"/>). The wall is an obstacle in the pathfinder
/// under the Hero's entity id, so every Unit walks round it; a shot or line an enemy fires across it hits the
/// Hero instead of what it was aimed at. Nothing pushes or drags the Hero meanwhile, and it takes no Order but its abilities.
/// </summary>
public sealed partial class Match
{
    private void SwitchWall(UnitState unit, HeroState hero, StandAsWall wall)
    {
        if (hero.IsWall)
        {
            hero.PackUp();
            Pathfinder.RemoveFootprint(unit.Id);
            Pathfinder.ApplyChanges();
            return;
        }

        ClearOrders(unit);
        unit.Queue.Clear();
        unit.Mover.Stop(this);
        unit.Forced.End();
        if (NearestVisibleEnemyUnit(unit.Side, unit.Position, Definitions.GetUnit(unit.Definition).SightRange, fightersOnly: false) is UnitState enemy)
        {
            FaceUnit(unit.Id, enemy.Position);
        }

        hero.StandAsWall(unit.Position, wall, unit.Yaw);
        Pathfinder.SetFootprint(unit.Id, hero.Wall);
        Pathfinder.ApplyChanges();
        PushOffWall(unit, hero.Wall);
    }

    /// <summary>Moves the Units standing where the wall came up to the nearest ground beside it.</summary>
    private void PushOffWall(UnitState hero, NavFootprint wall)
    {
        foreach (UnitState unit in _units)
        {
            if (unit != hero && unit.IsAlive && !unit.Forced.IsLeap && DistanceToWall(wall, unit.Position) < 0.01f
                && Pathfinder.TryFindNearestPoint(unit.Position, out Vector3 beside))
            {
                unit.Position = new Vector3(beside.X, GroundHeightAt(beside), beside.Z);
            }
        }
    }

    /// <summary>A dying wall leaves the navmesh with the tick's other removals.</summary>
    private void DropWall(UnitState unit)
    {
        if (unit.Hero is { IsWall: true } hero)
        {
            hero.PackUp();
            Pathfinder.RemoveFootprint(unit.Id);
        }
    }

    /// <summary>
    /// The nearest wall of an enemy of <paramref name="shooter"/> that the way from <paramref name="from"/> to
    /// <paramref name="to"/> crosses, and where; null when none does. <paramref name="target"/> itself doesn't count.
    /// </summary>
    private UnitState? WallAcross(SideId shooter, Vector3 from, Vector3 to, EntityId target, out Vector3 crossing)
    {
        UnitState? nearest = null;
        crossing = to;
        float best = float.MaxValue;
        foreach (SideId side in _sides)
        {
            if (MatchFormats.AreAllies(Settings.Format, side, shooter)
                || HeroInPlay(side) is not { Hero: { IsWall: true } hero } unit || unit.Id == target)
            {
                continue;
            }

            NavFootprint wall = hero.Wall;
            Vector3 along = new((float)SimMath.Cos(wall.YawRadians), 0f, (float)-SimMath.Sin(wall.YawRadians));
            Vector3 start = wall.Center - (along * (wall.Size.X * 0.5f));
            Vector3 end = wall.Center + (along * (wall.Size.X * 0.5f));
            if (CrossingShare(from, to, start, end) is float share && share < best)
            {
                best = share;
                nearest = unit;
                crossing = Vector3.Lerp(from, to, share);
            }
        }

        return nearest;
    }

    /// <summary>How far along the way from <paramref name="a"/> to <paramref name="b"/>, from 0 to 1, it crosses the one from <paramref name="c"/> to <paramref name="d"/> on the ground plane; null when they don't cross.</summary>
    private static float? CrossingShare(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        float abX = b.X - a.X;
        float abZ = b.Z - a.Z;
        float cdX = d.X - c.X;
        float cdZ = d.Z - c.Z;
        float cross = (abX * cdZ) - (abZ * cdX);
        if (SimMath.Abs(cross) < 1e-6f)
        {
            return null;
        }

        float share = (((c.X - a.X) * cdZ) - ((c.Z - a.Z) * cdX)) / cross;
        float across = (((c.X - a.X) * abZ) - ((c.Z - a.Z) * abX)) / cross;
        return share is >= 0f and <= 1f && across is >= 0f and <= 1f ? share : null;
    }

    private static float DistanceToWall(NavFootprint wall, Vector3 point)
    {
        float cos = (float)SimMath.Cos(wall.YawRadians);
        float sin = (float)SimMath.Sin(wall.YawRadians);
        float dx = point.X - wall.Center.X;
        float dz = point.Z - wall.Center.Z;
        float x = SimMath.Max(SimMath.Abs((dx * cos) - (dz * sin)) - (wall.Size.X * 0.5f), 0f);
        float z = SimMath.Max(SimMath.Abs((dx * sin) + (dz * cos)) - (wall.Size.Y * 0.5f), 0f);
        return SimMath.Sqrt((x * x) + (z * z));
    }

    /// <summary>Takes a Hero standing as a wall out of <paramref name="units"/>, refused in <paramref name="tally"/>: it takes no Order to go or attack until it packs up.</summary>
    private static void RefuseWalls(List<UnitState> units, UnitTally tally)
    {
        if (units.RemoveAll(static unit => unit.Hero is { IsWall: true }) > 0)
        {
            tally.Refuse(OrderRejection.StandsAsWall);
        }
    }
}
