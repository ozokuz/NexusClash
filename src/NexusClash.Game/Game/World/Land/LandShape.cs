using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.FogOfWar;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// The land beyond the edge of a Map: how far each spot is from the Map, and how high the ground lies there. It joins the Map at the height the Map ends with.
/// Spots are the corners of a grid of 1 m cells, the Map's own carried on by <see cref="Margin"/>.
/// </summary>
public sealed class LandShape
{
    /// <summary>How far below the top of the Fog of war everything beyond the Map ends, in metres.</summary>
    private const float UnderFog = 0.4f;

    /// <summary>How long the facets furthest out are, in cells.</summary>
    public const int CoarseStep = 4;

    /// <summary>How much the land rises on a metre at most, all in all: less than the camera looks down, so that it hides nothing of the Map.</summary>
    private const float Steepest = 1.1f;

    private readonly MapTerrain _terrain;
    private readonly LandLook _look;
    private readonly int _seed;
    private readonly float[] _distance;
    private readonly float[] _base;

    public LandShape(MapTerrain terrain, LandLook look, int seed)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(look);
        (_terrain, _look, _seed) = (terrain, look, seed);
        Ceiling = FogOfWarSystem.TopOver(terrain) - UnderFog;
        int width = Math.Max(CoarseStep, Mathf.CeilToInt(look.Width));
        Margin = new Vector2I(FillUp(width, terrain.CellsX), FillUp(width, terrain.CellsZ));
        CellsX = terrain.CellsX + (2 * Margin.X);
        CellsZ = terrain.CellsZ + (2 * Margin.Y);
        _distance = new float[(CellsX + 1) * (CellsZ + 1)];
        _base = new float[_distance.Length];
        Measure();
    }

    /// <summary>Nothing beyond the Map stands higher, so that Fog of war covers all of it.</summary>
    public float Ceiling { get; }

    /// <summary>How many cells it carries on on either side, along x and z.</summary>
    public Vector2I Margin { get; }

    public int CellsX { get; }

    public int CellsZ { get; }

    private int Index(int x, int z) => (z * (CellsX + 1)) + x;

    /// <summary>How far corner <paramref name="x"/>, <paramref name="z"/> is from the Map, in metres: 0 on it and at its edge.</summary>
    public float DistanceAt(int x, int z) => _distance[Index(x, z)];

    /// <summary>Where that corner is, on the base level.</summary>
    public Vector2 PlaceOf(float x, float z) => new(_terrain.Origin.X + x - Margin.X, _terrain.Origin.Y + z - Margin.Y);

    /// <summary>How far <paramref name="place"/> is from the Map, in metres; a little less than none for what lies outside this land.</summary>
    public float DistanceAt(Vector2 place)
    {
        float x = place.X - _terrain.Origin.X + Margin.X;
        float z = place.Y - _terrain.Origin.Y + Margin.Y;
        int cellX = Mathf.FloorToInt(x);
        int cellZ = Mathf.FloorToInt(z);
        if (cellX < 0 || cellZ < 0 || cellX >= CellsX || cellZ >= CellsZ)
        {
            return -1f;
        }

        return Mathf.Lerp(
            Mathf.Lerp(DistanceAt(cellX, cellZ), DistanceAt(cellX + 1, cellZ), x - cellX),
            Mathf.Lerp(DistanceAt(cellX, cellZ + 1), DistanceAt(cellX + 1, cellZ + 1), x - cellX), z - cellZ);
    }

    /// <summary>How high the ground lies at a corner beyond the Map.</summary>
    public float HeightAt(int x, int z) => HeightOf(PlaceOf(x, z), DistanceAt(x, z), _base[Index(x, z)]);

    /// <summary>How high the ground lies at <paramref name="place"/> beyond the Map.</summary>
    public float HeightAt(Vector2 place)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(place.X - _terrain.Origin.X + Margin.X), 0, CellsX);
        int z = Mathf.Clamp(Mathf.RoundToInt(place.Y - _terrain.Origin.Y + Margin.Y), 0, CellsZ);
        return HeightOf(place, Mathf.Max(0f, DistanceAt(place)), _base[Index(x, z)]);
    }

    /// <summary>How far the land has faded where it is <paramref name="distance"/> from the Map: 1 for all the way.</summary>
    public float HazeAt(float distance) => Mathf.SmoothStep(_look.HazeFrom, _look.HazeTo, distance);

    private float HeightOf(Vector2 place, float distance, float foot)
    {
        if (distance <= 0f)
        {
            return foot;
        }

        float rise = _look.Rise * Mathf.SmoothStep(0f, _look.RiseReach, distance);
        float crest = LandNoise.Crests(place.X / _look.RidgeSize, place.Y / _look.RidgeSize, _seed + 71);
        rise += _look.RidgeHeight * crest * crest * Mathf.SmoothStep(2f, _look.RiseReach * 2f, distance);
        rise += LandNoise.Hills(place.X * 0.4f, place.Y * 0.4f, _seed + 72) * _look.Relief * Mathf.SmoothStep(0f, 3f, distance);
        return Mathf.Min(foot + Mathf.Min(rise, distance * Steepest), Mathf.Max(foot, Ceiling - 0.5f));
    }

    private static int FillUp(int width, int cells)
    {
        // The whole has to be made of coarse steps, and so has each side with the finer part next to the Map.
        int margin = width;
        while ((cells + (2 * margin)) % CoarseStep != 0)
        {
            margin++;
        }

        return margin;
    }

    /// <summary>Finds for every corner the nearest one the Map touches, by passing it on from neighbour to neighbour.</summary>
    private void Measure()
    {
        int[] nearest = new int[_distance.Length];
        Array.Fill(nearest, -1);
        for (int z = 0; z <= CellsZ; z++)
        {
            for (int x = 0; x <= CellsX; x++)
            {
                float height = LowestAt(x - Margin.X, z - Margin.Y);
                bool touches = height < float.MaxValue;
                _distance[Index(x, z)] = touches ? 0f : float.MaxValue;
                _base[Index(x, z)] = touches ? height : 0f;
                nearest[Index(x, z)] = touches ? Index(x, z) : -1;
            }
        }

        for (int z = 0; z <= CellsZ; z++)
        {
            for (int x = 0; x <= CellsX; x++)
            {
                Take(x, z, -1, 0);
                Take(x, z, -1, -1);
                Take(x, z, 0, -1);
                Take(x, z, 1, -1);
            }

            for (int x = CellsX; x >= 0; x--)
            {
                Take(x, z, 1, 0);
            }
        }

        for (int z = CellsZ; z >= 0; z--)
        {
            for (int x = CellsX; x >= 0; x--)
            {
                Take(x, z, 1, 0);
                Take(x, z, 1, 1);
                Take(x, z, 0, 1);
                Take(x, z, -1, 1);
            }

            for (int x = 0; x <= CellsX; x++)
            {
                Take(x, z, -1, 0);
            }
        }

        void Take(int x, int z, int stepX, int stepZ)
        {
            int otherX = x + stepX;
            int otherZ = z + stepZ;
            if (otherX < 0 || otherZ < 0 || otherX > CellsX || otherZ > CellsZ || nearest[Index(otherX, otherZ)] < 0)
            {
                return;
            }

            int source = nearest[Index(otherX, otherZ)];
            float dx = x - (source % (CellsX + 1));
            float dz = z - (source / (CellsX + 1));
            float distance = Mathf.Sqrt((dx * dx) + (dz * dz));
            if (distance < _distance[Index(x, z)])
            {
                _distance[Index(x, z)] = distance;
                _base[Index(x, z)] = _base[source];
                nearest[Index(x, z)] = source;
            }
        }
    }

    /// <summary>The lowest ground of the Map at one of its corners; the greatest number where none of it touches that.</summary>
    private float LowestAt(int x, int z)
    {
        float lowest = float.MaxValue;
        for (int cellZ = z - 1; cellZ <= z; cellZ++)
        {
            for (int cellX = x - 1; cellX <= x; cellX++)
            {
                if (_terrain.IsInside(cellX, cellZ))
                {
                    lowest = Mathf.Min(lowest, MapGround.HeightAt(_terrain, _terrain.Index(cellX, cellZ), new Vector2(_terrain.Origin.X + x, _terrain.Origin.Y + z)));
                }
            }
        }

        return lowest;
    }
}
