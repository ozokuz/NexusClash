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
/// building step of the tick, and what the match still asks the nodes (sight until #21).
/// </summary>
public sealed partial class MatchController : IInterimNodeQueries
{
    private readonly List<Simulation.Navigation.NavObstacle> _terrainObstacles = new();

    /// <summary>
    /// Binds <paramref name="building"/> to the match: to the Side's starting HQ when it is that
    /// HQ's scene node, else to a building added for it (tests and a Map-less match stage them so).
    /// </summary>
    private void BindBuilding(Building building)
    {
        if (_simulation == null || building.IsBound || building.IsNetworkProxy)
        {
            return;
        }

        EntityId startingHq = _simulation.StartingHqOf(building.Side);
        if (building.Type == BuildingType.HQ && !startingHq.IsNone
            && (!_netIds.TryGetBuilding(startingHq.Value, out Building? drawn) || drawn == null || !GodotObject.IsInstanceValid(drawn) || drawn == building)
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

    /// <summary>Lists a static obstacle staged after the Map was made, so placement keeps clear of it.</summary>
    public void AddTerrainObstacle(Simulation.Navigation.NavObstacle obstacle)
    {
        _terrainObstacles.Add(obstacle);
        _simulation?.AddTerrainObstacle(obstacle);
    }

    /// <summary>A building left the match outside a tick (a test, an order): its footprint leaves the navmesh now, not at the end of the building step.</summary>
    internal void ApplyBuildingRemovalsOutsideTick()
    {
        if (!_runningTick)
        {
            _simulation?.ApplyBuildingRemovals();
        }
    }

    public bool IsFootprintVisible(SideId side, System.Numerics.Vector3 center, float halfX, float halfZ)
    {
        FogOfWarSystem? fog = _fogOfWar;
        if (fog == null || !fog.IsInitialized)
        {
            return true;
        }

        Vector3 c = center.ToGodot();
        float insetX = Mathf.Max(0.1f, halfX - 0.15f);
        float insetZ = Mathf.Max(0.1f, halfZ - 0.15f);
        return fog.IsPositionVisibleTo(side, c)
            && fog.IsPositionVisibleTo(side, c + new Vector3(insetX, 0f, insetZ))
            && fog.IsPositionVisibleTo(side, c + new Vector3(-insetX, 0f, insetZ))
            && fog.IsPositionVisibleTo(side, c + new Vector3(insetX, 0f, -insetZ))
            && fog.IsPositionVisibleTo(side, c + new Vector3(-insetX, 0f, -insetZ));
    }

    /// <summary>The obstacles a keyframe restore rebuilds the navmesh from: the match's buildings, then the scene's own footprints.</summary>
    private List<KeyValuePair<int, Simulation.Navigation.NavObstacle>> RestoredObstacles(SimulationMatch simulation)
    {
        return new List<KeyValuePair<int, Simulation.Navigation.NavObstacle>>(simulation.BuildingObstacles());
    }
}
