using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.FogOfWar;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// The building views of the simulation's match: nodes bound to its buildings by entity id, the
/// building step of the tick.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<(Node Owner, Simulation.Navigation.NavObstacle Obstacle)> _terrainObstacles = new();
    private readonly Dictionary<Node, EntityId> _terrainObstacleKeys = new();

    /// <summary>
    /// Binds <paramref name="building"/> to the match: to the Side's starting HQ when it is that
    /// HQ's scene node, else to a building added for it (tests and a Map-less match stage them so).
    /// </summary>
    private void BindBuilding(Building building)
    {
        if (_simulation == null || building.IsBound || building.IsRemoteView)
        {
            return;
        }

        EntityId startingHq = _simulation.StartingHqOf(building.Side);
        if (building.Type == BuildingType.HQ && !startingHq.IsNone
            && (!_views.TryGetBuilding(startingHq, out Building? drawn) || drawn == building)
            && _hqs.GetValueOrDefault(building.Side) == building)
        {
            building.Bind(_simulation, startingHq);
            return;
        }

        Vector3 position = building.IsInsideTree() ? building.GlobalPosition : building.Position;
        EntityId id = _simulation.AddBuilding(
            building.Side,
            DefinitionIds.Of(building.Type),
            position.ToNumerics(),
            building.Rotation.Y,
            building.IsUnderConstruction);
        building.Bind(_simulation, id);
    }

    /// <summary>
    /// Hands the match a static obstacle staged after the Map was made, drawn by <paramref name="owner"/>:
    /// placement keeps clear of it and the navmesh is cut round it once the match runs.
    /// </summary>
    public void AddTerrainObstacle(Node owner, Simulation.Navigation.NavObstacle obstacle)
    {
        _terrainObstacles.Add((owner, obstacle));
        if (_simulation != null)
        {
            _terrainObstacleKeys[owner] = _simulation.AddTerrainObstacle(obstacle);
        }
    }

    /// <summary>Takes the obstacle <paramref name="owner"/> staged back out of the match.</summary>
    public void RemoveTerrainObstacle(Node owner)
    {
        _terrainObstacles.RemoveAll(entry => entry.Owner == owner);
        if (_terrainObstacleKeys.Remove(owner, out EntityId key))
        {
            _simulation?.RemoveTerrainObstacle(key);
        }
    }

    /// <summary>Hands a freshly built match the obstacles staged before it existed, in the order they came.</summary>
    private void AddStagedTerrainObstacles(SimulationMatch simulation)
    {
        foreach ((Node owner, Simulation.Navigation.NavObstacle obstacle) in _terrainObstacles)
        {
            _terrainObstacleKeys[owner] = simulation.AddTerrainObstacle(obstacle);
        }
    }
}
