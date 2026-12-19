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
/// Static obstacles staged into the match after the Map was made (scene props, tests): placement
/// keeps clear of them and the match cuts the navmesh round them.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<(Node Owner, Simulation.Navigation.NavObstacle Obstacle)> _terrainObstacles = new();
    private readonly Dictionary<Node, EntityId> _terrainObstacleKeys = new();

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
