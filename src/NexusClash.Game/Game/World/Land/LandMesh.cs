using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// The ground as it is drawn: flat facets in the colours of a <see cref="LandLook"/>, on the Map (<see cref="LandTops"/>), down its Cliffs (<see cref="LandCliffs"/>)
/// and on the land beyond (<see cref="LandBeyond"/>). On the Map every facet lies exactly on the ground the simulation walks on. Only the light falls on it as if it
/// were rough, so nothing on it floats, sinks or is hidden.
/// </summary>
public sealed class LandMesh
{
    /// <summary>How many facets there are along a cell of the Map.</summary>
    internal const int Fine = 2;

    /// <summary>How long and wide a part of the ground is that is drawn or left out as one, in cells.</summary>
    private const int ChunkCells = 24;

    /// <summary>How far the finer part beyond the Map reaches, in cells.</summary>
    private const int NearBeyond = 24;

    private readonly MapTerrain _terrain;
    private readonly LandShape _shape;
    private readonly LandTops _tops;
    private readonly LandCliffs _cliffs;
    private readonly LandBeyond _beyond;
    private readonly Dictionary<Vector2I, ArrayMesh> _drawnTops = [];

    public LandMesh(GeneratedMap map, LandLook look, LandShape shape)
    {
        int seed = LandPlan.SeedOf(map);
        LandPalette palette = new(look, seed);
        CliffLine line = new(map.Terrain, seed);
        (_terrain, _shape) = (map.Terrain, shape);
        _tops = new LandTops(map, look, line, palette, seed);
        _cliffs = new LandCliffs(map.Terrain, look, shape, line, palette, seed);
        _beyond = new LandBeyond(map.Terrain, look, shape, palette, seed);
    }

    /// <summary>A piece of the land that is drawn as one.</summary>
    /// <param name="CastsShadow">False for level ground, which would only cost time in the shadows.</param>
    public readonly record struct Part(ArrayMesh Mesh, bool CastsShadow);

    /// <summary>All parts of the land that have anything to draw.</summary>
    public List<Part> Build()
    {
        List<(Action<Facets> Add, bool CastsShadow)> parts = [];
        Dictionary<int, Vector2I> tops = [];
        for (int z = 0; z < _terrain.CellsZ; z += ChunkCells)
        {
            for (int x = 0; x < _terrain.CellsX; x += ChunkCells)
            {
                Rect2I part = new(x, z, Math.Min(ChunkCells, _terrain.CellsX - x), Math.Min(ChunkCells, _terrain.CellsZ - z));
                tops[parts.Count] = new Vector2I(x / ChunkCells, z / ChunkCells);
                parts.Add((facets => _tops.AddTo(facets, part), false));
                parts.Add((facets => _cliffs.AddTo(facets, part), true));
            }
        }

        Vector2I near = new(NearMargin(_shape.Margin.X), NearMargin(_shape.Margin.Y));
        Rect2I fine = new(_shape.Margin - near, new Vector2I(_terrain.CellsX, _terrain.CellsZ) + (near * 2));
        for (int z = fine.Position.Y; z < fine.End.Y; z += ChunkCells)
        {
            for (int x = fine.Position.X; x < fine.End.X; x += ChunkCells)
            {
                Rect2I part = new(x, z, Math.Min(ChunkCells, fine.End.X - x), Math.Min(ChunkCells, fine.End.Y - z));
                parts.Add((facets => _beyond.AddTo(facets, part, 1, fine), true));
            }
        }

        const int farChunk = ChunkCells * 2;
        for (int z = 0; z < _shape.CellsZ; z += farChunk)
        {
            for (int x = 0; x < _shape.CellsX; x += farChunk)
            {
                Rect2I part = new(x, z, Math.Min(farChunk, _shape.CellsX - x), Math.Min(farChunk, _shape.CellsZ - z));
                parts.Add((facets => _beyond.AddTo(facets, part, LandShape.CoarseStep, fine), false));
            }
        }

        var built = new Facets[parts.Count];
        Parallel.For(0, parts.Count, i =>
        {
            built[i] = new Facets();
            parts[i].Add(built[i]);
        });
        List<Part> drawn = [];
        for (int i = 0; i < parts.Count; i++)
        {
            if (built[i].Count > 0)
            {
                drawn.Add(new Part(built[i].ToMesh(), parts[i].CastsShadow));
                if (tops.TryGetValue(i, out Vector2I chunk))
                {
                    _drawnTops[chunk] = drawn[^1].Mesh;
                }
            }
        }

        return drawn;
    }

    /// <summary>Bares the earth round <paramref name="spot"/>, where a Deposit was used up, or lets the ground be as it was. Only the colours of a few facets change.</summary>
    public void SetSpent(Vector2 spot, bool isSpent)
    {
        if (!_tops.SetSpent(spot, isSpent))
        {
            return;
        }

        foreach ((Vector2I cell, int first, Facets again) in _tops.Redraw(spot))
        {
            if (_drawnTops.TryGetValue(cell / ChunkCells, out ArrayMesh? mesh))
            {
                byte[] colours = again.ColourBytes();
                mesh.SurfaceUpdateAttributeRegion(0, first * (colours.Length / again.Count), colours);
            }
        }
    }

    /// <summary>The finer part ends where the coarse steps do.</summary>
    private static int NearMargin(int margin)
    {
        int near = Math.Min(NearBeyond, margin);
        return near + ((margin - near) % LandShape.CoarseStep);
    }
}
