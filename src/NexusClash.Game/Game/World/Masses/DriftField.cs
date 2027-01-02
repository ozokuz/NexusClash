using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// How high the drifts of a fill lie, at the corners of a grid of half metres: a bank at the edge of the cells they cover, here steep and there long, with crests across the wind further in. The edge swings
/// in and out of its cells by less than a step and cuts their corners, so that no side is straight. It never changes in a match.
/// </summary>
internal sealed class DriftField
{
    /// <summary>Under this height a corner lies below the ground.</summary>
    public const float Sunk = -0.07f;

    private const int Beyond = MassColumns.Beyond * 2;

    /// <summary>How far in the edge still counts, and how far round the share of covered ground is taken, in metres.</summary>
    private const int Deepest = 3;
    private const float Round = 2.2f;

    /// <summary>How high the snow lies where trees stand in it.</summary>
    private const float AtTrees = 0.6f;

    /// <summary>How far the edge moves from that of its cells at most, in metres.</summary>
    private const float MostAside = 0.5f;

    private readonly MapTerrain _terrain;
    private readonly bool _isDune;
    private readonly int _cornersX;
    private readonly float[] _heights;
    private readonly Vector2[] _places;

    /// <param name="coverOf">What lies on a cell, also beyond the edge of the Map.</param>
    /// <param name="isDune">True for dunes, with a steep side in the lee of the wind.</param>
    public DriftField(MapTerrain terrain, Func<int, int, Cover> coverOf, bool isDune = false)
    {
        _isDune = isDune;
        _terrain = terrain;
        _cornersX = (terrain.CellsX * 2) + (2 * Beyond) + 1;
        int cornersZ = (terrain.CellsZ * 2) + (2 * Beyond) + 1;
        _heights = new float[_cornersX * cornersZ];
        _places = new Vector2[_heights.Length];
        int cellsX = terrain.CellsX + (2 * MassColumns.Beyond);
        int cellsZ = terrain.CellsZ + (2 * MassColumns.Beyond);
        var covers = new Cover[cellsX * cellsZ];
        for (int i = 0; i < covers.Length; i++)
        {
            covers[i] = coverOf((i % cellsX) - MassColumns.Beyond, (i / cellsX) - MassColumns.Beyond);
        }

        for (int z = -Beyond; z < cornersZ - Beyond; z++)
        {
            for (int x = -Beyond; x < _cornersX - Beyond; x++)
            {
                Shape(x, z, At);
            }
        }

        Cover At(int x, int z) => x < -MassColumns.Beyond || z < -MassColumns.Beyond || x >= cellsX - MassColumns.Beyond || z >= cellsZ - MassColumns.Beyond ? Cover.Open : covers[((z + MassColumns.Beyond) * cellsX) + x + MassColumns.Beyond];
    }

    /// <summary>What lies on a cell.</summary>
    internal enum Cover
    {
        Open,

        /// <summary>A tree that stands in the snow.</summary>
        Tree,
        Snow,
    }

    /// <summary>How high the snow lies over the ground at a corner, which are counted from that of the Map in half metres; below 0 where its edge runs into the ground.</summary>
    public float HeightAt(int x, int z) => _heights[Number(x, z)];

    /// <summary>Where a corner is.</summary>
    public Vector2 PlaceOf(int x, int z) => _places[Number(x, z)];

    private int Number(int x, int z) => ((z + Beyond) * _cornersX) + x + Beyond;

    private void Shape(int cornerX, int cornerZ, Func<int, int, Cover> coverAt)
    {
        (float x, float z) = (cornerX * 0.5f, cornerZ * 0.5f);
        float toOpen = Deepest;
        float toTree = Deepest;
        float weights = 0f;
        float covered = 0f;
        Vector2 inwards = Vector2.Zero;
        for (int cellZ = Mathf.FloorToInt(z - Deepest); cellZ <= z + Deepest; cellZ++)
        {
            for (int cellX = Mathf.FloorToInt(x - Deepest); cellX <= x + Deepest; cellX++)
            {
                Cover cover = coverAt(cellX, cellZ);
                float dx = Mathf.Max(0f, Mathf.Max(cellX - x, x - cellX - 1f));
                float dz = Mathf.Max(0f, Mathf.Max(cellZ - z, z - cellZ - 1f));
                float away = Mathf.Sqrt((dx * dx) + (dz * dz));
                if (cover == Cover.Open)
                {
                    toOpen = Mathf.Min(toOpen, away);
                }
                else if (cover == Cover.Tree)
                {
                    toTree = Mathf.Min(toTree, away);
                }

                Vector2 way = new(cellX + 0.5f - x, cellZ + 0.5f - z);
                float weight = Mathf.Max(0f, 1f - (way.LengthSquared() / (Round * Round)));
                weights += weight;
                if (cover != Cover.Open)
                {
                    covered += weight;
                    inwards += way * weight;
                }
            }
        }

        // The share of covered ground round it rounds off the corners; the way to the edge alone would keep them.
        float share = covered / weights;
        Vector2 at = new(_terrain.Origin.X + x, _terrain.Origin.Y + z);
        Vector2 place = at + (new Vector2(LandNoise.Hash(cornerX, cornerZ, 61) - 0.5f, LandNoise.Hash(cornerX, cornerZ, 62) - 0.5f) * 0.27f);
        float height = Mathf.Min(_isDune ? DuneAt(at, toOpen, share) : BankAt(at, toOpen, share), AtTrees + BankAt(at, toTree, 1f));
        if (toOpen <= 0f)
        {
            height = Sunk;
            float aside = ((0.5f - share) * 1.5f) + (LandNoise.Smooth(at.X * 0.42f, at.Y * 0.42f, 66) * 0.34f);
            place += inwards.Normalized() * Mathf.Clamp(aside, -MostAside, MostAside);
        }

        _heights[Number(cornerX, cornerZ)] = height;
        _places[Number(cornerX, cornerZ)] = place;
    }

    /// <summary>A long rise to the wind, a crest like a knife and a steep side behind it, all of it lower towards the edge.</summary>
    private static float DuneAt(Vector2 at, float depth, float share)
    {
        float along = at.Dot(MassMesh.Wind) + (3.6f * LandNoise.Smooth(at.X / 15f, at.Y / 15f, 63)) + (0.7f * LandNoise.Smooth(at.X / 5f, at.Y / 5f, 64));
        float wave = Mathf.PosMod(along / 10.5f, 1f);
        float rise = wave < 0.74f ? Mathf.Pow(wave / 0.74f, 1.25f) : (1f - wave) / 0.26f;
        float high = 2.1f + (0.9f * LandNoise.Smooth(at.X / 12f, at.Y / 12f, 65));
        float up = Mathf.Min(1f, depth / Deepest) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp((share - 0.45f) / 0.4f, 0f, 1f));
        return (0.45f * up) + ((0.75f + (high * rise)) * up * up * (2.6f - (1.6f * up)));
    }

    private static float BankAt(Vector2 at, float depth, float share)
    {
        float bank = 1.5f + (0.8f * LandNoise.Smooth(at.X * 0.19f, at.Y * 0.19f, 67));
        float rest = 1f - Mathf.Min(1f, depth / bank);
        Vector2 wind = at.Rotated(0.5f);
        float crest = LandNoise.Crests(wind.X / 7.5f, wind.Y / 19f, 63);
        float inner = 1.6f + (1.7f * crest * crest) + (LandNoise.Smooth(at.X * 0.3f, at.Y * 0.3f, 64) * 0.25f);
        return inner * (1f - (rest * rest)) * Mathf.Lerp(0.7f, 1f, Mathf.Clamp((share - 0.45f) / 0.4f, 0f, 1f));
    }
}
