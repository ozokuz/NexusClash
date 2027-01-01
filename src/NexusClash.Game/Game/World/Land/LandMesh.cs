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

    /// <summary>The finer parts beyond the Map, by where they are among all of those, and which of them have other colours now.</summary>
    private readonly Dictionary<Vector2I, ArrayMesh> _drawnBeyond = [];
    private readonly HashSet<Vector2I> _oldBeyond = [];
    private readonly Rect2I _fine;

    public LandMesh(GeneratedMap map, LandLook look, LandShape shape)
    {
        int seed = LandPlan.SeedOf(map);
        LandPalette palette = new(look, seed);
        CliffLine line = new(map.Terrain, seed);
        (_terrain, _shape) = (map.Terrain, shape);
        _tops = new LandTops(map, look, line, palette, seed);
        _cliffs = new LandCliffs(map.Terrain, look, shape, line, palette, _tops, seed);
        Vector2I near = new(NearMargin(shape.Margin.X), NearMargin(shape.Margin.Y));
        _fine = new Rect2I(shape.Margin - near, new Vector2I(map.Terrain.CellsX, map.Terrain.CellsZ) + (near * 2));
        _beyond = new LandBeyond(map.Terrain, look, shape, palette, _tops, seed);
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

        Dictionary<int, Vector2I> beyond = [];
        for (int z = 0; z * ChunkCells < _fine.Size.Y; z++)
        {
            for (int x = 0; x * ChunkCells < _fine.Size.X; x++)
            {
                Vector2I chunk = new(x, z);
                beyond[parts.Count] = chunk;
                parts.Add((facets => AddBeyond(facets, chunk), true));
            }
        }

        const int farChunk = ChunkCells * 2;
        for (int z = 0; z < _shape.CellsZ; z += farChunk)
        {
            for (int x = 0; x < _shape.CellsX; x += farChunk)
            {
                Rect2I part = new(x, z, Math.Min(farChunk, _shape.CellsX - x), Math.Min(farChunk, _shape.CellsZ - z));
                parts.Add((facets => _beyond.AddTo(facets, part, LandShape.CoarseStep, _fine), false));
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

                if (beyond.TryGetValue(i, out chunk))
                {
                    _drawnBeyond[chunk] = drawn[^1].Mesh;
                }
            }
        }

        return drawn;
    }

    /// <summary>Bares the earth round <paramref name="spot"/>, where a Deposit was used up, or lets the ground be as it was. Only the colours of a few facets change.
    /// Call <see cref="RedrawBeyond"/> after the last spot.</summary>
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

        foreach (Vector2I cell in _tops.BeyondRound(spot))
        {
            _oldBeyond.Add((cell + _shape.Margin - _fine.Position) / ChunkCells);
        }
    }

    /// <summary>Lets the bare earth of the spots that were set run on beyond the edge of the Map.</summary>
    public void RedrawBeyond()
    {
        foreach (Vector2I chunk in _oldBeyond)
        {
            if (_drawnBeyond.TryGetValue(chunk, out ArrayMesh? mesh))
            {
                Facets again = new();
                AddBeyond(again, chunk);
                again.Replace(mesh);
            }
        }

        _oldBeyond.Clear();
    }

    private void AddBeyond(Facets facets, Vector2I chunk)
    {
        Vector2I from = _fine.Position + (chunk * ChunkCells);
        _beyond.AddTo(facets, new Rect2I(from, (_fine.End - from).Min(Vector2I.One * ChunkCells)), 1, _fine);
    }

    /// <summary>The finer part ends where the coarse steps do.</summary>
    private static int NearMargin(int margin)
    {
        int near = Math.Min(NearBeyond, margin);
        return near + ((margin - near) % LandShape.CoarseStep);
    }
}
