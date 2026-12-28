using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DotRecast.Recast;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// The footprint side of <see cref="DotRecastPathfinder"/>: footprints change by entity id, mark the
/// tiles they reach dirty, and <see cref="ApplyChanges"/> or <see cref="Restore"/> voxelise only
/// those tiles again. The pathfinder remembers the footprints its tiles were built with, so a restore
/// rebuilds only where the restored footprints differ from them.
/// </summary>
public sealed partial class DotRecastPathfinder
{
    public void SetFootprint(EntityId entityId, NavFootprint footprint)
    {
        if (_footprints.TryGetValue(entityId, out NavFootprint old))
        {
            if (old == footprint)
            {
                return;
            }

            MarkDirty(old);
        }

        _footprints[entityId] = footprint;
        FootprintsVersion++;
        _pendingRemovals.Remove(entityId);
        MarkDirty(footprint);
    }

    public bool RemoveFootprint(EntityId entityId)
    {
        if (!_footprints.Remove(entityId, out NavFootprint old))
        {
            return false;
        }

        FootprintsVersion++;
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
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> footprints,
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> pendingRemovals,
        int navigationVersion)
    {
        ArgumentNullException.ThrowIfNull(footprints);
        ArgumentNullException.ThrowIfNull(pendingRemovals);
        _footprints.Clear();
        FootprintsVersion++;
        _pendingRemovals.Clear();
        foreach (KeyValuePair<EntityId, NavFootprint> entry in footprints)
        {
            _footprints.Add(entry.Key, entry.Value);
        }

        List<EntityId> removing = new();
        foreach (KeyValuePair<EntityId, NavFootprint> entry in pendingRemovals)
        {
            _footprints[entry.Key] = entry.Value;
            removing.Add(entry.Key);
        }

        // Changes not yet applied never reached the tiles: what counts is how the restored footprints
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
            RemoveFootprint(id);
        }
    }

    /// <summary>Voxelises the dirty tiles again, puts the navmesh together and remembers the footprints it was built with.</summary>
    private void RebuildDirtyTiles()
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavmeshRebuild);
        try
        {
            if (!_opened.SequenceEqual(_bakedOpened))
            {
                BakeOpened();
            }

            SyncConvexVolumes();
            _lastRebuiltTiles.Clear();
            BuildTiles([.. _dirtyTiles]);
            _dirtyTiles.Clear();
            AssembleNavMesh();
            RememberBaked();
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavmeshRebuild);
        }
    }

    /// <summary>Marks the tiles of every footprint that was added, removed or moved since the tiles were built.</summary>
    private void MarkDirtyAgainstBaked()
    {
        MarkChanged(_bakedOpened, _opened);
        foreach (KeyValuePair<EntityId, NavFootprint> entry in _baked)
        {
            if (!_footprints.TryGetValue(entry.Key, out NavFootprint now) || now != entry.Value)
            {
                MarkDirty(entry.Value);
            }
        }

        foreach (KeyValuePair<EntityId, NavFootprint> entry in _footprints)
        {
            if (!_baked.TryGetValue(entry.Key, out NavFootprint then) || then != entry.Value)
            {
                MarkDirty(entry.Value);
            }
        }
    }

    private void RememberBaked()
    {
        _baked.Clear();
        foreach (KeyValuePair<EntityId, NavFootprint> entry in _footprints)
        {
            _baked.Add(entry.Key, entry.Value);
        }
    }

    /// <summary>Marks every tile whose voxelised area (the tile plus its border) the footprint's volume reaches.</summary>
    private void MarkDirty(NavFootprint footprint)
    {
        Vector2[] corners = footprint.Corners();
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

    private void AddVolume(NavFootprint footprint, int area)
    {
        Vector2[] corners = footprint.Corners();
        float[] verts = new float[corners.Length * 3];
        for (int i = 0; i < corners.Length; i++)
        {
            verts[i * 3] = corners[i].X;
            verts[i * 3 + 1] = footprint.Center.Y;
            verts[i * 3 + 2] = corners[i].Y;
        }

        _geometry.AddConvexVolume(verts, footprint.Center.Y - FootprintDepth, footprint.Center.Y + FootprintRise, new RcAreaModification(area));
    }
}
