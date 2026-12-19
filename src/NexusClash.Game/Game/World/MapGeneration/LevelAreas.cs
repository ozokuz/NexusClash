using System.Collections.Generic;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// The flat areas of a <see cref="MapTerrain"/>: 4-connected walkable cells of one Elevation level,
/// leaving out Ramps. Cliffs bound them; Ramps join them.
/// </summary>
internal sealed class LevelAreas
{
    private readonly int[] areaOf;
    private readonly List<int> levels = new();
    private readonly List<List<int>> cells = new();

    private LevelAreas(int cellCount)
    {
        areaOf = new int[cellCount];
        System.Array.Fill(areaOf, -1);
    }

    public int Count => cells.Count;

    public static LevelAreas Compute(MapTerrain terrain)
    {
        LevelAreas areas = new(terrain.CellCount);
        Stack<int> open = new();
        for (int start = 0; start < terrain.CellCount; start++)
        {
            if (areas.areaOf[start] >= 0 || !IsAreaCell(terrain, start))
            {
                continue;
            }

            int id = areas.cells.Count;
            int level = terrain.LevelAt(start);
            List<int> members = new();
            areas.cells.Add(members);
            areas.levels.Add(level);
            areas.areaOf[start] = id;
            open.Push(start);
            while (open.Count > 0)
            {
                int cell = open.Pop();
                members.Add(cell);
                int x = terrain.XOf(cell);
                int z = terrain.ZOf(cell);
                Visit(terrain, areas, open, id, level, x - 1, z);
                Visit(terrain, areas, open, id, level, x + 1, z);
                Visit(terrain, areas, open, id, level, x, z - 1);
                Visit(terrain, areas, open, id, level, x, z + 1);
            }

            members.Sort();
        }

        return areas;
    }

    /// <summary>The area of cell <paramref name="index"/>, or -1 for unwalkable and Ramp cells.</summary>
    public int AreaOf(int index) => areaOf[index];

    public int Level(int area) => levels[area];

    public int Size(int area) => cells[area].Count;

    public IReadOnlyList<int> Cells(int area) => cells[area];

    /// <summary>The level most of the area's outside border cells stand on; -1 when it touches no other area.</summary>
    public int MostCommonNeighbourLevel(MapTerrain terrain, int area)
    {
        Dictionary<int, int> counts = new();
        foreach (int cell in cells[area])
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

        int other = areaOf[terrain.Index(x, z)];
        if (other < 0 || other == area)
        {
            return;
        }

        int level = levels[other];
        counts[level] = counts.GetValueOrDefault(level) + 1;
    }

    private static bool IsAreaCell(MapTerrain terrain, int index) => terrain.IsWalkable(index) && !terrain.IsRamp(index);

    private static void Visit(MapTerrain terrain, LevelAreas areas, Stack<int> open, int id, int level, int x, int z)
    {
        if (!terrain.InGrid(x, z))
        {
            return;
        }

        int n = terrain.Index(x, z);
        if (areas.areaOf[n] >= 0 || !IsAreaCell(terrain, n) || terrain.LevelAt(n) != level)
        {
            return;
        }

        areas.areaOf[n] = id;
        open.Push(n);
    }
}
