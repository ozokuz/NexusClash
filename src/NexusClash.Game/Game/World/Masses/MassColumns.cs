using System;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// The columns a mass consists of, as the generator laid it: where each stands and how high it is. There is one for each cell of the Map, so the mass ends exactly where its cells do, and more
/// beyond the edge of the Map, whatever its shape, where the mass runs on and breaks off unevenly. Each of those belongs to a cell at the edge. Nothing here changes while a match runs: taking a piece
/// out leaves the other columns as they are, but for those beyond the edge that would stand too high right behind open ground.
/// </summary>
internal sealed class MassColumns
{
    /// <summary>How many columns the mass goes on beyond the edge of the Map at most, sloping down.</summary>
    public const int Beyond = 10;

    /// <summary>How far it goes on at least, in metres.</summary>
    private const float LeastReach = 2.5f;

    /// <summary>From how far beyond the edge its outline out there strays from that on the edge, and by how many cells at most.</summary>
    private const float StrayFrom = 1.5f;
    private const float Stray = 3f;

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
    private readonly Func<int, bool> _isOpen;
    private readonly Func<int, bool>? _isTree;

    /// <summary>The cell each column belongs to, and how far from the Map it stands: 0 on it.</summary>
    private readonly int[] _cells;
    private readonly float[] _distances;

    /// <param name="isOpen">True for a cell where no rock stands now.</param>
    /// <param name="isTree">For drifts or heaps in place of columns: true for a cell where a tree, or any piece of another fill, stands among them. Null for columns.</param>
    /// <param name="isDune">True for drifts that are dunes.</param>
    /// <param name="isHeap">True for heaps, false for drifts.</param>
    public MassColumns(MapTerrain terrain, GeneratedFill fill, Func<int, bool> isOpen, Func<int, bool>? isTree = null, bool isHeap = false, bool isDune = false)
    {
        _terrain = terrain;
        _fill = fill;
        _isOpen = isOpen;
        _columnsX = terrain.CellsX + (2 * Beyond);
        int columnsZ = terrain.CellsZ + (2 * Beyond);
        _cells = new int[_columnsX * columnsZ];
        _distances = new float[_cells.Length];
        FindNearestCells();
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
                float height = !fill.Covers(cell) ? 0f : IsBeyond(x, z) ? HeightBeyond(x, z, _depths[cell]) : HeightOver(x, z, _depths[cell]);
                _heights[NumberOf(x, z)] = height;
                Highest = Mathf.Max(Highest, GroundAt(cell) + height);
            }
        }

        _isTree = isTree;
        if (isTree != null && isHeap)
        {
            Heap = new HeapField(terrain, IsOwn);
            LieAs(Heap.HeightAt);
        }
        else if (isTree != null)
        {
            Drift = new DriftField(terrain, (x, z) => _heights[NumberOf(x, z)] <= 0f ? DriftField.Cover.Open : isTree(CellOf(x, z)) ? DriftField.Cover.Tree : DriftField.Cover.Snow, isDune);
            LieAs(Drift.HeightAt);
        }
    }

    /// <summary>The drifts it consists of; null for columns and heaps.</summary>
    public DriftField? Drift { get; }

    /// <summary>The heaps it consists of; null for columns and drifts.</summary>
    public HeapField? Heap { get; }

    /// <summary>True where nothing of the fill stood from the start, no tree either.</summary>
    public bool IsOpenGround(int x, int z) => !IsIn(x, z) || _heights[NumberOf(x, z)] <= 0f;

    /// <summary>True where a drift or heap lay from the start.</summary>
    public bool IsOwn(int x, int z) => IsIn(x, z) && _heights[NumberOf(x, z)] > 0f && _isTree?.Invoke(CellOf(x, z)) == false;

    /// <summary>How high the highest top is, over the zero of the Map.</summary>
    public float Highest { get; }

    /// <summary>The cell that a column belongs to: its own, or beyond the edge of the Map one of the nearest.</summary>
    public int CellOf(int x, int z) => _cells[NumberOf(Math.Clamp(x, -Beyond, _terrain.CellsX + Beyond - 1), Math.Clamp(z, -Beyond, _terrain.CellsZ + Beyond - 1))];

    /// <summary>How far beyond the edge of the Map a column stands, in metres; 0 on the Map.</summary>
    public float DistanceOf(int x, int z) => _distances[NumberOf(x, z)];

    public bool IsBeyond(int x, int z) => DistanceOf(x, z) > 0f;

    /// <summary>True where the mass runs on beyond the edge of the Map.</summary>
    public bool RunsOnAt(int x, int z) => IsIn(x, z) && IsBeyond(x, z) && _heights[NumberOf(x, z)] > 0f;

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
    public float TopOf(int x, int z)
    {
        int cell = CellOf(x, z);
        float height = _heights[NumberOf(x, z)];
        float distance = DistanceOf(x, z);
        // It hides nothing of the ground that was opened in front of it.
        return GroundAt(cell) + (distance > 0f && _isOpen(cell) ? Mathf.Min(height, 0.5f + (distance * (1.1f + (LandNoise.Hash(x, z, 13) * 0.2f)))) : height);
    }

    /// <summary>How far a cell of the mass is from open ground, in metres and no more than five.</summary>
    public float DepthAt(int cell) => _depths[cell];

    private int NumberOf(int x, int z) => ((z + Beyond) * _columnsX) + x + Beyond;

    /// <summary>Gives every column the height of the drift or heap in its middle, which the cursor and lines of sight follow.</summary>
    private void LieAs(Func<int, int, float> heightAt)
    {
        for (int z = -Beyond; z < _terrain.CellsZ + Beyond; z++)
        {
            for (int x = -Beyond; x < _terrain.CellsX + Beyond; x++)
            {
                if (_heights[NumberOf(x, z)] > 0f)
                {
                    _heights[NumberOf(x, z)] = Mathf.Max(0.1f, heightAt((x * 2) + 1, (z * 2) + 1));
                }
            }
        }
    }

    private float HeightOver(int x, int z, float depth)
    {
        Vector2 middle = MiddleOf(x, z);
        float hills = LandNoise.Hills(middle.X * 0.15f, middle.Y * 0.15f, 7);
        // Along the edge it is one wall: its columns differ little, and none hides those behind it.
        float height = depth < Wall
            ? 2.3f + (hills * 0.6f) + ((LandNoise.Hash(x, z, 4) - 0.5f) * 0.5f)
            : 2.5f + (hills * 1.1f) + (depth * 0.22f) + ((LandNoise.Hash(x, z, 3) - 0.5f) * 0.9f);
        return Mathf.Max(LeastHeight, height);
    }

    /// <summary>How high a column beyond the edge is, lower and less even the further out; 0 where the mass has broken off.</summary>
    private float HeightBeyond(int x, int z, float depth)
    {
        Vector2 middle = MiddleOf(x, z);
        float distance = DistanceOf(x, z);
        float wide = Mathf.Clamp(0.5f + (LandNoise.Hills(middle.X * 0.17f, middle.Y * 0.17f, 51) * 0.8f), 0f, 1f);
        float reach = Mathf.Lerp(LeastReach, Beyond - 1f, wide) + ((LandNoise.Hash(x, z, 14) - 0.5f) * 2.4f);
        if (distance > reach)
        {
            return 0f;
        }

        float uneven = 1f - (LandNoise.Hash(x, z, 15) * 0.35f * Mathf.Min(1f, distance / 3f));
        return HeightOver(x, z, depth) * (1f - (0.75f * distance / reach)) * uneven;
    }

    /// <summary>Finds for every column beyond the edge the nearest cell of the Map, by passing it on from neighbour to neighbour, and lets those further out stray to one beside that.</summary>
    private void FindNearestCells()
    {
        for (int number = 0; number < _cells.Length; number++)
        {
            (int x, int z) = PlaceOf(number);
            bool isInside = _terrain.IsInside(x, z);
            _cells[number] = isInside ? _terrain.Index(x, z) : -1;
            _distances[number] = isInside ? 0f : float.MaxValue;
        }

        // There and back twice, as a Map may be hollow.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int number = 0; number < _cells.Length; number++)
            {
                Take(number, -1, 0);
                Take(number, -1, -1);
                Take(number, 0, -1);
                Take(number, 1, -1);
            }

            for (int number = _cells.Length - 1; number >= 0; number--)
            {
                Take(number, 1, 0);
                Take(number, 1, 1);
                Take(number, 0, 1);
                Take(number, -1, 1);
            }
        }

        int[] nearest = [.. _cells];
        for (int number = 0; number < _cells.Length; number++)
        {
            float stray = Mathf.Clamp(_distances[number] - StrayFrom, 0f, Stray);
            if (stray > 0f)
            {
                (int x, int z) = PlaceOf(number);
                int otherX = x + Mathf.RoundToInt(Mathf.Clamp(LandNoise.Hills(x * 0.3f, z * 0.3f, 52) * 1.6f, -1f, 1f) * stray);
                int otherZ = z + Mathf.RoundToInt(Mathf.Clamp(LandNoise.Hills(x * 0.3f, z * 0.3f, 53) * 1.6f, -1f, 1f) * stray);
                _cells[number] = nearest[NumberOf(Math.Clamp(otherX, -Beyond, _terrain.CellsX + Beyond - 1), Math.Clamp(otherZ, -Beyond, _terrain.CellsZ + Beyond - 1))];
            }
        }

        void Take(int number, int stepX, int stepZ)
        {
            (int x, int z) = PlaceOf(number);
            if (!IsIn(x + stepX, z + stepZ) || _cells[NumberOf(x + stepX, z + stepZ)] is not (>= 0 and int cell))
            {
                return;
            }

            float dx = Mathf.Max(0f, Math.Abs(x - _terrain.XOf(cell)) - 0.5f);
            float dz = Mathf.Max(0f, Math.Abs(z - _terrain.ZOf(cell)) - 0.5f);
            float distance = Mathf.Sqrt((dx * dx) + (dz * dz));
            if (distance < _distances[number])
            {
                _distances[number] = distance;
                _cells[number] = cell;
            }
        }

        (int X, int Z) PlaceOf(int number) => ((number % _columnsX) - Beyond, (number / _columnsX) - Beyond);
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
