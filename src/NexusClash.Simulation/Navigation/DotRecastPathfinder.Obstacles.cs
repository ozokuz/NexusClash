using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// The obstacle side of <see cref="DotRecastPathfinder"/>: obstacles change by entity id, mark the
/// tiles they reach dirty, and <see cref="ApplyChanges"/> or <see cref="Restore"/> voxelise only
/// those tiles again. The pathfinder remembers the obstacles its tiles were built with, so a restore
/// rebuilds only where the restored obstacles differ from them.
/// </summary>
public sealed partial class DotRecastPathfinder
{
    public void SetObstacle(EntityId entityId, NavObstacle obstacle)
    {
        if (_obstacles.TryGetValue(entityId, out NavObstacle old))
        {
            if (old == obstacle)
            {
                return;
            }

            MarkDirty(old);
        }

        _obstacles[entityId] = obstacle;
        _pendingRemovals.Remove(entityId);
        MarkDirty(obstacle);
    }

    public bool RemoveObstacle(EntityId entityId)
    {
        if (!_obstacles.Remove(entityId, out NavObstacle old))
        {
            return false;
        }

        _pendingRemovals.Add(entityId);
        MarkDirty(old);
        return true;
    }

    public void ApplyChanges()
    {
        if (_dirtyTiles.Count == 0)
        {
            _pendingRemovals.Clear();
            return;
        }

        RebuildDirtyTiles();
        _pendingRemovals.Clear();
        NavigationVersion++;
    }

    public void Restore(
        IEnumerable<KeyValuePair<EntityId, NavObstacle>> obstacles,
        IEnumerable<KeyValuePair<EntityId, NavObstacle>> pendingRemovals,
        int navigationVersion)
    {
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(pendingRemovals);
        _obstacles.Clear();
        _pendingRemovals.Clear();
        foreach (KeyValuePair<EntityId, NavObstacle> entry in obstacles)
        {
            _obstacles.Add(entry.Key, entry.Value);
        }

        List<EntityId> removing = new();
        foreach (KeyValuePair<EntityId, NavObstacle> entry in pendingRemovals)
        {
            _obstacles[entry.Key] = entry.Value;
            removing.Add(entry.Key);
        }

        // Changes not yet applied never reached the tiles: what counts is how the restored obstacles
        // differ from those the tiles were built with.
        _dirtyTiles.Clear();
        MarkDirtyAgainstBaked();
        _lastRebuiltTiles.Clear();
        if (_dirtyTiles.Count > 0)
        {
            RebuildDirtyTiles();
        }

        NavigationVersion = navigationVersion;
        foreach (EntityId id in removing)
        {
            RemoveObstacle(id);
        }
    }

    /// <summary>Voxelises the dirty tiles again, puts the navmesh together and remembers the obstacles it was built with.</summary>
    private void RebuildDirtyTiles()
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavmeshRebuild);
        try
        {
            SyncConvexVolumes();
            _lastRebuiltTiles.Clear();
            foreach (int index in _dirtyTiles)
            {
                BuildTile(index % _tilesX, index / _tilesX);
            }

            _dirtyTiles.Clear();
            AssembleNavMesh();
            RememberBaked();
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavmeshRebuild);
        }
    }

    /// <summary>Marks the tiles of every obstacle that was added, removed or moved since the tiles were built.</summary>
    private void MarkDirtyAgainstBaked()
    {
        foreach (KeyValuePair<EntityId, NavObstacle> entry in _baked)
        {
            if (!_obstacles.TryGetValue(entry.Key, out NavObstacle now) || now != entry.Value)
            {
                MarkDirty(entry.Value);
            }
        }

        foreach (KeyValuePair<EntityId, NavObstacle> entry in _obstacles)
        {
            if (!_baked.TryGetValue(entry.Key, out NavObstacle then) || then != entry.Value)
            {
                MarkDirty(entry.Value);
            }
        }
    }

    private void RememberBaked()
    {
        _baked.Clear();
        foreach (KeyValuePair<EntityId, NavObstacle> entry in _obstacles)
        {
            _baked.Add(entry.Key, entry.Value);
        }
    }

    /// <summary>Marks every tile whose voxelised area (the tile plus its border) the obstacle's volume reaches.</summary>
    private void MarkDirty(NavObstacle obstacle)
    {
        Vector2[] corners = obstacle.Corners();
        Vector2 min = corners[0];
        Vector2 max = corners[0];
        foreach (Vector2 corner in corners)
        {
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }

        // One voxel of slack on top of the border covers rounding where the volume meets a voxel edge.
        float reach = (_config.BorderSize + 1) * VoxelSize;
        float tileEdge = TileVoxels * VoxelSize;
        int minX = SimMath.Max(0, (int)SimMath.Floor((min.X - reach - _boundsMin.X) / tileEdge));
        int maxX = SimMath.Min(_tilesX - 1, (int)SimMath.Floor((max.X + reach - _boundsMin.X) / tileEdge));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((min.Y - reach - _boundsMin.Z) / tileEdge));
        int maxZ = SimMath.Min(_tilesZ - 1, (int)SimMath.Floor((max.Y + reach - _boundsMin.Z) / tileEdge));
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                _dirtyTiles.Add(z * _tilesX + x);
            }
        }
    }
}
