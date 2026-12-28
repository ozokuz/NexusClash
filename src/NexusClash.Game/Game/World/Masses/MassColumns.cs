using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// The columns a mass consists of, as the generator laid it: where each stands and how high it is. There is one for each cell of the Map, so the mass ends exactly where its cells do, and a few rows more
/// beyond the edge of the Map, which belong to the cells at the edge. Nothing here changes while a match runs: taking a piece out leaves the other columns as they are.
/// </summary>
internal sealed class MassColumns
{
    /// <summary>How many columns the mass goes on beyond the edge of the Map, sloping down.</summary>
    public const int Beyond = 3;

    /// <summary>How far inside the mass differences to its edge still count, in cells.</summary>
    private const int DeepestCells = 5;

    /// <summary>How near to the edge a column belongs to the wall, in metres.</summary>
    private const float Wall = 1.3f;

    private const float LeastHeight = 1.5f;

    /// <summary>How far a corner strays from where six even sides would have it.</summary>
    private const float Jitter = 0.36f;

    private readonly MapTerrain _terrain;
    private readonly GeneratedFill _fill;
    private readonly float[] _depths;
    private readonly float[] _heights;
    private readonly int _columnsX;

    public MassColumns(MapTerrain terrain, GeneratedFill fill)
    {
        _terrain = terrain;
        _fill = fill;
        _columnsX = terrain.CellsX + (2 * Beyond);
        int columnsZ = terrain.CellsZ + (2 * Beyond);
        _depths = new float[terrain.CellCount];
        for (int cell = 0; cell < _depths.Length; cell++)
        {
            _depths[cell] = fill.Covers(cell) ? DepthOf(cell) : 0f;
        }

        _heights = new float[_columnsX * columnsZ];
        for (int z = -Beyond; z < terrain.CellsZ + Beyond; z++)
        {
            for (int x = -Beyond; x < terrain.CellsX + Beyond; x++)
            {
                int cell = CellOf(x, z);
                float height = fill.Covers(cell) ? HeightOver(x, z, _depths[cell]) : 0f;
                _heights[NumberOf(x, z)] = height;
                Highest = Mathf.Max(Highest, GroundAt(cell) + height);
            }
        }
    }

    /// <summary>How high the highest top is, over the zero of the Map.</summary>
    public float Highest { get; }

    /// <summary>The cell that a column belongs to: its own, or beyond the edge of the Map the nearest.</summary>
    public int CellOf(int x, int z) => _terrain.Index(Math.Clamp(x, 0, _terrain.CellsX - 1), Math.Clamp(z, 0, _terrain.CellsZ - 1));

    public bool IsIn(int x, int z) => x >= -Beyond && z >= -Beyond && x < _terrain.CellsX + Beyond && z < _terrain.CellsZ + Beyond;

    /// <summary>The columns beside one, in the order of its sides.</summary>
    public static (int X, int Z) Beside(int x, int z, int side)
    {
        int shift = z & 1;
        return side switch
        {
            0 => (x + 1, z),
            1 => (x + shift, z + 1),
            2 => (x - 1 + shift, z + 1),
            3 => (x - 1, z),
            4 => (x - 1 + shift, z - 1),
            _ => (x + shift, z - 1),
        };
    }

    /// <summary>The middle of a column. Every second row stands half a column further on, but never leaves its cell.</summary>
    public Vector2 MiddleOf(int x, int z) => new(_terrain.Origin.X + x + 0.25f + ((z & 1) * 0.5f), _terrain.Origin.Y + z + 0.5f);

    /// <summary>The column over a spot.</summary>
    public (int X, int Z) At(float x, float z)
    {
        int row = Mathf.FloorToInt(z - _terrain.Origin.Y);
        return (Mathf.FloorToInt(x - _terrain.Origin.X + 0.25f - ((row & 1) * 0.5f)), row);
    }

    /// <summary>The corner between a column and those on side <paramref name="side"/> and the next. All three get the same.</summary>
    public Vector2 CornerOf(int x, int z, int side)
    {
        (int x1, int z1) = Beside(x, z, side);
        (int x2, int z2) = Beside(x, z, (side + 1) % 6);
        int alongX = (2 * (x + x1 + x2)) + (z & 1) + (z1 & 1) + (z2 & 1);
        int alongZ = z + z1 + z2;
        Vector2 even = (MiddleOf(x, z) + MiddleOf(x1, z1) + MiddleOf(x2, z2)) / 3f;
        return even + (new Vector2(LandNoise.Hash(alongX, alongZ, 1) - 0.5f, LandNoise.Hash(alongX, alongZ, 2) - 0.5f) * Jitter);
    }

    public float GroundAt(int cell) => _terrain.CellHeight(cell);

    /// <summary>How high the middle of a column's top is over the zero of the Map.</summary>
    public float TopOf(int x, int z) => GroundAt(CellOf(x, z)) + _heights[NumberOf(x, z)];

    /// <summary>How far a cell of the mass is from open ground, in metres and no more than five.</summary>
    public float DepthAt(int cell) => _depths[cell];

    private int NumberOf(int x, int z) => ((z + Beyond) * _columnsX) + x + Beyond;

    private float HeightOver(int x, int z, float depth)
    {
        Vector2 middle = MiddleOf(x, z);
        float hills = LandNoise.Hills(middle.X * 0.15f, middle.Y * 0.15f, 7);
        // Along the edge it is one wall: its columns differ little, and none hides those behind it.
        float height = depth < Wall
            ? 2.3f + (hills * 0.6f) + ((LandNoise.Hash(x, z, 4) - 0.5f) * 0.5f)
            : 2.5f + (hills * 1.1f) + (depth * 0.22f) + ((LandNoise.Hash(x, z, 3) - 0.5f) * 0.9f);
        int beyond = Math.Max(Math.Max(-x, x - _terrain.CellsX + 1), Math.Max(-z, z - _terrain.CellsZ + 1));
        return Mathf.Max(LeastHeight, height) * (1f - (Math.Max(0, beyond) / 5f));
    }

    private float DepthOf(int cell)
    {
        int cellX = _terrain.XOf(cell);
        int cellZ = _terrain.ZOf(cell);
        int least = DeepestCells * DeepestCells;
        for (int dz = -DeepestCells; dz <= DeepestCells; dz++)
        {
            for (int dx = -DeepestCells; dx <= DeepestCells; dx++)
            {
                int away = (dx * dx) + (dz * dz);
                if (away < least && !_fill.Covers(CellOf(cellX + dx, cellZ + dz)))
                {
                    least = away;
                }
            }
        }

        return Mathf.Sqrt(least) - 0.5f;
    }
}
