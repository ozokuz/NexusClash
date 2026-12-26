using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What a Keyframe keeps of the navmesh, and how it comes back.</summary>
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
}
