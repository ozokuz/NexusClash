using System;
using System.Collections.Generic;
using System.Linq;
using DotRecast.Core;
using DotRecast.Detour;
using DotRecast.Recast;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// Ground that opens because an Obstacle of the Map is gone. The mesh of the Map stays as it was made, and each tile gets the opened ground after it, so a tile far
/// from it comes out the same whether or not anything was opened.
/// </summary>
public sealed partial class DotRecastPathfinder
{
    /// <summary>The tiles as built without any footprint, for <see cref="TerrainWalls"/>. Clones share them until one opens ground.</summary>
    private DtMeshData?[] _bareTiles;
    private NavFootprint[] _opened = [];

    /// <summary>The ground the tiles were last built with: <see cref="_opened"/> as of the last rebuild.</summary>
    private NavFootprint[] _bakedOpened = [];
    private (float[] Vertices, int[] Faces) _openedGround = ([], []);

    public void SetOpened(IReadOnlyList<NavFootprint> grounds)
    {
        ArgumentNullException.ThrowIfNull(grounds);
        NavFootprint[] before = _opened;
        _opened = [.. grounds];
        MarkChanged(before, _opened);
    }

    private void MarkChanged(NavFootprint[] before, NavFootprint[] after)
    {
        foreach (NavFootprint ground in before.Except(after).Concat(after.Except(before)))
        {
            MarkDirty(ground);
        }
    }

    /// <summary>Puts the opened ground into the geometry, and works out the walls of the terrain anew from the tiles it touches.</summary>
    private void BakeOpened()
    {
        _openedGround = Triangles([.. _opened.Select(ground => GroundQuad.Level(ground.Center, ground.Size))]);
        _geometry.ClearConvexVolumes();
        SortedSet<int> waiting = [.. _dirtyTiles];
        _dirtyTiles.Clear();
        MarkChanged(_bakedOpened, _opened);
        _bareTiles = [.. _bareTiles];
        RcContext context = new();
        foreach (int index in _dirtyTiles)
        {
            _bareTiles[index] = BuildTile(context, index % _tilesX, index / _tilesX);
        }

        _dirtyTiles.UnionWith(waiting);
        _bakedOpened = _opened;
        _terrainWalls = CollectWalls(Assemble(_bareTiles.Select(CloneTile)));
    }

    private void AddOpened(RcContext context, RcHeightfield solid)
    {
        (float[] vertices, int[] faces) = _openedGround;
        if (faces.Length > 0)
        {
            int[] areas = new int[faces.Length / 3];
            Array.Fill(areas, RcRecast.RC_WALKABLE_AREA);
            RcRasterizations.RasterizeTriangles(context, vertices, faces, areas, areas.Length, solid, _config.WalkableClimb);
        }
    }
}
