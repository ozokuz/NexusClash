using System.Collections.Generic;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Finds the pockets of a Map a Robot could stand in but never walk to: ground behind a neck
/// narrower than a Robot, which a 1 m grid would join but the navmesh closes
/// (<see cref="GroundDistanceField"/>). The rest of the Map is the largest region a Robot can walk
/// around in. <see cref="MapElevation"/> levels pockets into the ground around them, and
/// <see cref="TryTrim"/> cuts whatever is left out of the outline, so every spot a Robot can stand
/// on is joined to every other.
/// </summary>
public static class ReachableGround
{
    /// <summary>
    /// The ground distance from inside the largest region a Robot can walk around, and the pockets
    /// outside it: groups of 8-adjacent cells with room to stand, in cell order.
    /// </summary>
    public static GroundDistanceField FindPockets(MapTerrain terrain, out List<List<int>> pockets)
    {
        // Where a Robot has room to stand doesn't depend on where a field starts.
        var room = GroundDistanceField.From(terrain, 0);
        GroundDistanceField? main = null;
        int mainSize = -1;
        bool[] covered = new bool[terrain.CellCount];
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            if (covered[cell] || !terrain.IsWalkable(cell) || !room.HasRoomToStand(cell))
            {
                continue;
            }

            var field = GroundDistanceField.From(terrain, cell);

            int size = 0;
            for (int i = 0; i < terrain.CellCount; i++)
            {
                if (field.IsReachable(i))
                {
                    covered[i] = true;
                    size++;
                }
            }

            if (size > mainSize)
            {
                main = field;
                mainSize = size;
            }
        }

        pockets = new List<List<int>>();
        if (main == null)
        {
            return room;
        }

        bool[] grouped = new bool[terrain.CellCount];
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            if (!grouped[cell] && IsPocketCell(terrain, main, cell))
            {
                pockets.Add(Group(terrain, main, cell, grouped));
            }
        }

        return main;
    }

    /// <summary>
    /// Generator stage: cuts every pocket out of the outline, so no Robot, building or Cluster can
    /// end up somewhere the other ground doesn't reach. Ramp cells stay, as a Ramp is drawn whole.
    /// A pocket larger than <see cref="MapGenerationRules.MinPlateauArea"/> would leave a visible
    /// hole, so the attempt fails instead and the Map is re-rolled.
    /// </summary>
    public static bool TryTrim(MapDraft draft, MapRandom random, out string failure)
    {
        failure = string.Empty;
        FindPockets(draft.Terrain, out List<List<int>> pockets);
        foreach (List<int> pocket in pockets)
        {
            if (pocket.Count > draft.Rules.MinPlateauArea)
            {
                failure = "Part of the Map is cut off by a gap too narrow for a Robot.";
                return false;
            }
        }

        foreach (List<int> pocket in pockets)
        {
            foreach (int cell in pocket)
            {
                if (!draft.Terrain.IsRamp(cell))
                {
                    draft.Terrain.SetInside(cell, false);
                }
            }
        }

        return true;
    }

    private static bool IsPocketCell(MapTerrain terrain, GroundDistanceField main, int cell)
    {
        return terrain.IsWalkable(cell) && main.HasRoomToStand(cell) && !main.IsReachable(cell);
    }

    private static List<int> Group(MapTerrain terrain, GroundDistanceField main, int start, bool[] grouped)
    {
        List<int> group = new();
        Stack<int> open = new();
        grouped[start] = true;
        open.Push(start);
        while (open.Count > 0)
        {
            int cell = open.Pop();
            group.Add(cell);
            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!terrain.InGrid(x + dx, z + dz))
                    {
                        continue;
                    }

                    int n = terrain.Index(x + dx, z + dz);
                    if (!grouped[n] && IsPocketCell(terrain, main, n))
                    {
                        grouped[n] = true;
                        open.Push(n);
                    }
                }
            }
        }

        group.Sort();
        return group;
    }
}
