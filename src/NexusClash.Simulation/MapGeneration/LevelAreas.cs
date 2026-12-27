using System.Collections.Generic;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The flat areas of a <see cref="MapTerrain"/>: 4-connected walkable cells of one Elevation level,
/// leaving out Ramps. Cliffs bound them; Ramps join them.
/// </summary>
internal sealed class LevelAreas
{
    /// <summary>Stands for the level of a cell that is part of no area.</summary>
    private const int NoArea = -1;

    private readonly int[] _areaOf;
    private readonly List<int> _levels = new();
    private readonly List<List<int>> _cells = new();

    private LevelAreas(int cellCount)
    {
        _areaOf = new int[cellCount];
        System.Array.Fill(_areaOf, -1);
    }

    public int Count => _cells.Count;

    public static LevelAreas Compute(MapTerrain terrain)
    {
        // Ramps are planned again and again, and each time this looks at every cell.
        LevelAreas areas = new(terrain.CellCount);
        int[] areaOf = areas._areaOf;
        int[] level = new int[terrain.CellCount];
        for (int cell = 0; cell < level.Length; cell++)
        {
            level[cell] = terrain.IsWalkable(cell) && !terrain.IsRamp(cell) ? terrain.LevelAt(cell) : NoArea;
        }

        int[] open = new int[terrain.CellCount];
        int width = terrain.CellsX;
        for (int start = 0; start < level.Length; start++)
        {
            if (areaOf[start] >= 0 || level[start] == NoArea)
            {
                continue;
            }

            int id = areas._cells.Count;
            areas._cells.Add([]);
            areas._levels.Add(level[start]);
            areaOf[start] = id;
            open[0] = start;
            for (int count = 1; count > 0;)
            {
                int cell = open[--count];
                int x = cell % width;
                Visit(x > 0, cell - 1, ref count);
                Visit(x < width - 1, cell + 1, ref count);
                Visit(cell >= width, cell - width, ref count);
                Visit(cell < level.Length - width, cell + width, ref count);
            }

            void Visit(bool isInGrid, int next, ref int count)
            {
                if (isInGrid && areaOf[next] < 0 && level[next] == level[start])
                {
                    areaOf[next] = id;
                    open[count++] = next;
                }
            }
        }

        for (int cell = 0; cell < level.Length; cell++)
        {
            if (areaOf[cell] >= 0)
            {
                areas._cells[areaOf[cell]].Add(cell);
            }
        }

        return areas;
    }

    /// <summary>The area of cell <paramref name="index"/>, or -1 for unwalkable and Ramp cells.</summary>
    public int AreaOf(int index) => _areaOf[index];

    public int Level(int area) => _levels[area];

    public int Size(int area) => _cells[area].Count;

    public IReadOnlyList<int> Cells(int area) => _cells[area];

    /// <summary>The level most of the area's outside border cells stand on; -1 when it touches no other area.</summary>
    public int MostCommonNeighbourLevel(MapTerrain terrain, int area)
    {
        Dictionary<int, int> counts = new();
        foreach (int cell in _cells[area])
        {
            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            Tally(terrain, area, counts, x - 1, z);
            Tally(terrain, area, counts, x + 1, z);
            Tally(terrain, area, counts, x, z - 1);
            Tally(terrain, area, counts, x, z + 1);
        }

        int best = -1;
        int bestCount = 0;
        foreach (KeyValuePair<int, int> entry in counts)
        {
            if (entry.Value > bestCount || (entry.Value == bestCount && entry.Key < best))
            {
                best = entry.Key;
                bestCount = entry.Value;
            }
        }

        return best;
    }

    private void Tally(MapTerrain terrain, int area, Dictionary<int, int> counts, int x, int z)
    {
        if (!terrain.InGrid(x, z))
        {
            return;
        }

        int other = _areaOf[terrain.Index(x, z)];
        if (other < 0 || other == area)
        {
            return;
        }

        int level = _levels[other];
        counts[level] = counts.GetValueOrDefault(level) + 1;
    }
}
