using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Questions about the ground and the navmesh, what a Keyframe keeps of it, and how it comes back.</summary>
public sealed partial class Match
{
    /// <summary>
    /// Rebuilds the navmesh after a restore from the Map's terrain, then every live building's and
    /// undepleted Deposit's footprint and every Hero's wall under its id, and puts the navigation version back, so Units
    /// repath exactly as they did when the keyframe was taken. Footprints that were waiting to leave
    /// the navmesh wait again.
    /// </summary>
    private void RestoreNavigation(int navigationVersion, List<EntityId> pendingRemovals)
    {
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = new();
        List<KeyValuePair<EntityId, NavFootprint>> removing = new();
        foreach (DepositState deposit in _deposits)
        {
            KeyValuePair<EntityId, NavFootprint> entry = new(deposit.Id, FootprintOf(deposit));
            if (!deposit.IsDepleted)
            {
                obstacles.Add(entry);
            }
            else if (pendingRemovals.Contains(deposit.Id))
            {
                removing.Add(entry);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (!building.IsSolid)
            {
                continue;
            }

            KeyValuePair<EntityId, NavFootprint> entry = new(building.Id, building.NavFootprint);
            if (building.IsAlive)
            {
                obstacles.Add(entry);
            }
            else if (pendingRemovals.Contains(building.Id))
            {
                removing.Add(entry);
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Hero is { IsWall: true } hero)
            {
                obstacles.Add(new(unit.Id, hero.Wall));
            }
        }

        if (_exchange is Economy.Exchange exchange)
        {
            obstacles.Add(new(exchange.Id, exchange.NavFootprint));
        }

        if (_roads is Roads.RoadNetwork roads)
        {
            obstacles.AddRange(roads.WallFootprints(GroundHeightAt));
        }

        if (RampBarrier is { } barrier)
        {
            obstacles.Add(barrier);
        }

        for (int i = 0; i < _glades.Count; i++)
        {
            obstacles.AddRange(CoverFootprints(i));
        }

        Pathfinder.Restore(obstacles, removing, navigationVersion);
    }

    /// <summary>
    /// The buildings whose footprints were taken out of the navmesh but wait for the next
    /// <see cref="ApplyBuildingRemovals"/> (or other rebuild), in id order: until then paths still go round them.
    /// </summary>
    private List<EntityId> WalkPendingRemovals(IStateWalker walker)
    {
        List<EntityId> pending = new();
        if (!walker.IsReading)
        {
            foreach (EntityId id in Pathfinder.PendingRemovals)
            {
                // Positive ids are the match's buildings and Deposits; Rail-bed, below zero, never waits.
                if (id.Value > 0)
                {
                    pending.Add(id);
                }
            }
        }

        int count = pending.Count;
        walker.Walk(ref count);
        for (int i = 0; i < count; i++)
        {
            int id = walker.IsReading ? 0 : pending[i].Value;
            walker.Walk(ref id);
            if (walker.IsReading)
            {
                pending.Add(new EntityId(id));
            }
        }

        return pending;
    }

    /// <summary>Ground height of the Map under <paramref name="point"/>; 0 without a Map.</summary>
    public float GroundHeightAt(Vector3 point) => Map?.Terrain.HeightAt(point) ?? 0f;

    /// <summary>
    /// The navmesh point nearest <paramref name="point"/>, when it lies within
    /// <paramref name="maxSampleDistance"/> across the ground.
    /// </summary>
    /// <param name="closed">What <see cref="ClosedTo"/> says for whoever wants to stand there.</param>
    public bool TrySampleNavMesh(Vector3 point, float maxSampleDistance, out Vector3 sampled, ushort closed = 0)
    {
        sampled = point;
        float vertical = SimMath.Max(maxSampleDistance, 2.5f);
        if (!Pathfinder.TryFindNearestPoint(point, out Vector3 nearest, new Vector3(maxSampleDistance, vertical, maxSampleDistance), closed))
        {
            return false;
        }

        if (UnitMover.FlatDistance(nearest, point) > maxSampleDistance)
        {
            return false;
        }

        sampled = nearest;
        return true;
    }

    /// <summary>The corners of the path from <paramref name="from"/> to <paramref name="to"/>; empty when there is none.</summary>
    public Vector3[] FindPath(Vector3 from, Vector3 to, ushort closed = 0)
    {
        IReadOnlyList<Vector3> corners = Pathfinder.FindPath(from, to, closed).Corners;
        var path = new Vector3[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            path[i] = corners[i];
        }

        return path;
    }
}
