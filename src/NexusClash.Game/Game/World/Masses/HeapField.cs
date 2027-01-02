using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// How high the heaps of a fill lie, at the corners of a grid of half metres, as they were tipped: here a long low slope, there a steep one, with a ragged foot that runs out over the ground before them. It
/// never changes in a match.
/// </summary>
internal sealed class HeapField
{
    private const int Beyond = MassColumns.Beyond * 2;

    /// <summary>How far in the edge still counts, in metres.</summary>
    private const float Deepest = 5f;

    private readonly MapTerrain _terrain;
    private readonly Func<int, int, bool> _covers;
    private readonly int _cornersX;
    private readonly float[] _heights;
    private readonly float[] _depths;

    /// <param name="covers">True where a heap lies on a cell from the start, also beyond the edge of the Map.</param>
    public HeapField(MapTerrain terrain, Func<int, int, bool> covers)
    {
        _terrain = terrain;
        _covers = covers;
        _cornersX = (terrain.CellsX * 2) + (2 * Beyond) + 1;
        int cornersZ = (terrain.CellsZ * 2) + (2 * Beyond) + 1;
        _heights = new float[_cornersX * cornersZ];
        _depths = new float[_heights.Length];
        for (int z = -Beyond; z < cornersZ - Beyond; z++)
        {
            for (int x = -Beyond; x < _cornersX - Beyond; x++)
            {
                float depth = DepthOf(x, z);
                _depths[Number(x, z)] = depth;
                _heights[Number(x, z)] = HeightOf(x, z, depth);
            }
        }
    }

    /// <summary>How high the heap is over the ground at a corner, which are counted from that of the Map in half metres.</summary>
    public float HeightAt(int x, int z) => _heights[Number(x, z)];

    /// <summary>How far a corner is from the nearest cell without a heap, in metres and no more than five.</summary>
    public float DepthAt(int x, int z) => _depths[Number(x, z)];

    /// <summary>Where a corner is, a little aside from where the grid has it.</summary>
    public Vector2 PlaceOf(int x, int z) => new(
        _terrain.Origin.X + (x * 0.5f) + ((LandNoise.Hash(x, z, 61) - 0.5f) * 0.27f),
        _terrain.Origin.Y + (z * 0.5f) + ((LandNoise.Hash(x, z, 62) - 0.5f) * 0.27f));

    /// <summary>Where the foot of the heap lies before a corner at its edge: further out on one stretch than on the next, and round the corners of its cells.</summary>
    public Vector2 FootOf(int x, int z)
    {
        (float atX, float atZ) = (x * 0.5f, z * 0.5f);
        Vector2 outwards = Vector2.Zero;
        for (int cellZ = Mathf.FloorToInt(atZ - 1.5f); cellZ < atZ + 1.5f; cellZ++)
        {
            for (int cellX = Mathf.FloorToInt(atX - 1.5f); cellX < atX + 1.5f; cellX++)
            {
                outwards += _covers(cellX, cellZ) ? Vector2.Zero : new Vector2(cellX + 0.5f - atX, cellZ + 0.5f - atZ);
            }
        }

        float far = 0.75f + (0.75f * LandNoise.Smooth(x * 0.17f, z * 0.17f, 70)) + (0.3f * (LandNoise.Hash(x, z, 71) - 0.5f));
        return PlaceOf(x, z) + (outwards.Normalized() * Mathf.Max(0.12f, far));
    }

    private int Number(int x, int z) => ((z + Beyond) * _cornersX) + x + Beyond;

    private static float HeightOf(int x, int z, float depth)
    {
        Vector2 at = new(x * 0.5f, z * 0.5f);
        // On some stretches the heap only begins further in, behind a strip of low scrap.
        float within = Mathf.Max(0f, depth - (1.5f * Mathf.Max(0f, LandNoise.Hills(at.X * 0.2f, at.Y * 0.2f, 72) - 0.05f)));
        float edge = 0.5f + (0.34f * LandNoise.Smooth(at.X * 0.45f, at.Y * 0.45f, 66));
        float inner = 2.3f + (1.3f * LandNoise.Smooth(at.X * 0.17f, at.Y * 0.17f, 68)) + (0.35f * LandNoise.Smooth(at.X * 0.5f, at.Y * 0.5f, 69));
        float slope = 2.6f + (1.4f * LandNoise.Smooth(at.X * 0.21f, at.Y * 0.21f, 67));
        float up = Mathf.Min(1f, within / slope);
        return Mathf.Max(0.05f, edge + ((inner - edge) * up * (1.75f - (0.75f * up))) + ((LandNoise.Hash(x, z, 65) - 0.5f) * 0.12f));
    }

    private float DepthOf(int cornerX, int cornerZ)
    {
        (float x, float z) = (cornerX * 0.5f, cornerZ * 0.5f);
        float least = Deepest * Deepest;
        for (int cellZ = Mathf.FloorToInt(z - Deepest); cellZ <= z + Deepest; cellZ++)
        {
            for (int cellX = Mathf.FloorToInt(x - Deepest); cellX <= x + Deepest; cellX++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(cellX - x, x - cellX - 1f));
                float dz = Mathf.Max(0f, Mathf.Max(cellZ - z, z - cellZ - 1f));
                float away = (dx * dx) + (dz * dz);
                if (away < least && !_covers(cellX, cellZ))
                {
                    least = away;
                }
            }
        }

        return Mathf.Sqrt(least);
    }
}
