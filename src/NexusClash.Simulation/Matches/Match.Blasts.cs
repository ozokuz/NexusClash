using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Shots that burst (<see cref="BlastRecord"/>): one lands on its target, at the near wall of a building, or
/// scatters off it, and hurts every enemy near there alike. A shield stops the shot only for its bearer.
/// </summary>
public sealed partial class Match
{
    private void Burst(
        EntityId shooter, SideId side, Vector3 from, Vector3 muzzle, EntityId target, TargetShape shape, Vector3 aim, int damage, BlastRecord blast, ShotResult result)
    {
        Vector3 at = shape.IsBox ? ClosestEdgePoint(shape.Center, shape.Footprint, from) : shape.Center;
        if (result == ShotResult.Scattered)
        {
            double angle = Random.NextDouble() * SimMath.Pi * 2.0;
            float distance = (float)Random.NextDouble() * blast.ScatterDistance;
            at += new Vector3((float)SimMath.Cos(angle) * distance, 0f, (float)SimMath.Sin(angle) * distance);
        }

        _tickEvents.Add(new ShotFired(_tick, side, muzzle, shooter, target, at with { Y = aim.Y }, result, blast.Radius));
        foreach (EntityId hit in EnemiesNear(side, at, blast.Radius))
        {
            if (hit != target || result != ShotResult.Blocked)
            {
                bool landed = DealDamage(hit, damage, shooter, side);
                DrainMagazine(shooter, hit);
                if (landed)
                {
                    GiveHitConditions(shooter, hit);
                }
            }
        }
    }

    /// <summary>The enemies of <paramref name="side"/> that can be hit and whose edge is within <paramref name="radius"/> of <paramref name="at"/>: Units, then buildings, by id.</summary>
    private List<EntityId> EnemiesNear(SideId side, Vector3 at, float radius)
    {
        List<EntityId> near = [];
        foreach (UnitState unit in _units)
        {
            if (unit.CanBeHit && !MatchFormats.AreAllies(Settings.Format, unit.Side, side) && UnitEdgeDistance(unit, at) <= radius)
            {
                near.Add(unit.Id);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && !MatchFormats.AreAllies(Settings.Format, building.Side, side) && DistanceToEdge(building, at) <= radius)
            {
                near.Add(building.Id);
            }
        }

        return near;
    }
}
