using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Generator stage that raises Elevation levels and joins them with Ramps (#106). It runs before
/// <see cref="HqPlacement"/>. The highest cells of a smooth seeded noise field are raised so
/// roughly the Elevation coverage stands above the base, each higher level nested inside the one
/// below with a terrace of it all round; levels are opened so no plateau has slivers, and tiny
/// areas merge into their surroundings. Then every raised area gets a Ramp down to the level
/// below, and more Ramps join any parts of the Map still cut off, judged by ground path. An area
/// with no room for a Ramp is lowered instead. A Flat Map draws no random numbers, so it comes out
/// exactly as it did before Elevation existed.
/// </summary>
public static class MapElevation
{
    private const int MaxSmallAreaPasses = 8;
    private const int MaxReachPasses = 8;
    private const int MaxPocketPasses = 3;

    public static bool TryRaise(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        failure = MapFailure.None;
        if (draft.Settings.IsFlat)
        {
            return true;
        }

        MapTerrain terrain = draft.Terrain;
        MapGenerationRules rules = draft.Rules;
        int[] level = RaiseLevels(terrain, random, SimMath.Min(draft.Settings.ElevationLevels, MapSettings.MaxElevationLevels),
            draft.Settings.ElevationCoverage / 100.0, rules with { ElevationFeatureSize = rules.ElevationFeatureSize * draft.HillPercent / 100f }, draft.OpenMiddle);
        for (int i = 0; i < terrain.CellCount; i++)
        {
            terrain.SetLevel(i, level[i]);
        }

        if (TryJoinLevels(terrain, rules, random))
        {
            return true;
        }

        failure = "Elevation cut the Map into parts no Ramp can join.";
        return false;
    }

    /// <summary>Merges areas that are too small, and joins all that is left with Ramps; false when that can't be.</summary>
    internal static bool TryJoinLevels(MapTerrain terrain, MapGenerationRules rules, MapRandom random, int pocketPasses = MaxPocketPasses, Func<MapRamp, bool>? isBarred = null)
    {
        MergeSmallAreas(terrain, rules.MinPlateauArea);
        for (int pass = 0; pass < pocketPasses - MaxPocketPasses + MaxReachPasses; pass++)
        {
            if (!RampPlanner.TryConnect(terrain, rules, random, isBarred))
            {
                break;
            }

            // A Ramp cut into a narrow edge can leave a sliver no ground path reaches; merge it and replan.
            if (MergeUnreachableAreas(terrain))
            {
                continue;
            }

            // A neck narrower than a Unit can cut off a pocket of a level: level it into the
            // ground around it and replan, for a few passes. Pockets left after that are cut
            // out of the Map (ReachableGround.TryTrim).
            if (pass < pocketPasses && LevelPockets(terrain))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    /// <summary>Merges every flat area no ground path reaches from the largest one into its surroundings; false when there is none.</summary>
    private static bool MergeUnreachableAreas(MapTerrain terrain)
    {
        var areas = LevelAreas.Compute(terrain);
        int largest = -1;
        for (int area = 0; area < areas.Count; area++)
        {
            if (largest < 0 || areas.Size(area) > areas.Size(largest))
            {
                largest = area;
            }
        }

        if (largest < 0)
        {
            return false;
        }

        var field = GroundDistanceField.From(terrain, areas.Cells(largest)[0]);
        bool merged = false;
        for (int area = 0; area < areas.Count; area++)
        {
            if (AnyReachable(field, areas.Cells(area)))
            {
                continue;
            }

            int target = areas.MostCommonNeighbourLevel(terrain, area);
            foreach (int cell in areas.Cells(area))
            {
                terrain.SetLevel(cell, target >= 0 ? target : 0);
            }

            merged = true;
        }

        return merged;
    }

    /// <summary>
    /// Moves each pocket a Unit can't walk to onto the level most of the reachable ground around
    /// it stands on, joining it to that ground; false when no pocket changed.
    /// </summary>
    private static bool LevelPockets(MapTerrain terrain)
    {
        GroundDistanceField main = ReachableGround.FindPockets(terrain, out List<List<int>> pockets);
        bool changed = false;
        foreach (List<int> pocket in pockets)
        {
            HashSet<int> members = new(pocket);
            int target = MostCommonReachableNeighbourLevel(terrain, main, members);
            if (target < 0)
            {
                continue;
            }

            foreach (int cell in pocket)
            {
                if (!terrain.IsRamp(cell) && terrain.LevelAt(cell) != target)
                {
                    terrain.SetLevel(cell, target);
                    changed = true;
                }
            }
        }

        return changed;
    }

    private static int MostCommonReachableNeighbourLevel(MapTerrain terrain, GroundDistanceField main, HashSet<int> pocket)
    {
        SortedDictionary<int, int> counts = new();
        foreach (int cell in pocket)
        {
            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            foreach ((int nx, int nz) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
            {
                if (!terrain.InGrid(nx, nz))
                {
                    continue;
                }

                int n = terrain.Index(nx, nz);
                if (pocket.Contains(n) || !terrain.IsWalkable(n) || terrain.IsRamp(n) || !main.IsReachable(n))
                {
                    continue;
                }

                int level = terrain.LevelAt(n);
                counts[level] = counts.GetValueOrDefault(level) + 1;
            }
        }

        int best = -1;
        int bestCount = 0;
        foreach (KeyValuePair<int, int> entry in counts)
        {
            if (entry.Value > bestCount)
            {
                best = entry.Key;
                bestCount = entry.Value;
            }
        }

        return best;
    }

    private static bool AnyReachable(GroundDistanceField field, IReadOnlyList<int> cells)
    {
        foreach (int cell in cells)
        {
            if (field.IsReachable(cell))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Two octaves of smoothed value noise over the grid, drawn from the attempt's random stream.</summary>
    private static double[] Noise(MapTerrain terrain, float featureSize, MapRandom random)
    {
        double[] noise = new double[terrain.CellCount];
        AddOctave(terrain, noise, SimMath.Max(4.0, featureSize), 1.0, random);
        AddOctave(terrain, noise, SimMath.Max(2.0, featureSize * 0.5), 0.5, random);
        return noise;
    }

    private static void AddOctave(MapTerrain terrain, double[] noise, double spacing, double weight, MapRandom random)
    {
        int latticeX = (int)SimMath.Ceiling(terrain.CellsX / spacing) + 2;
        int latticeZ = (int)SimMath.Ceiling(terrain.CellsZ / spacing) + 2;
        double[] lattice = new double[latticeX * latticeZ];
        for (int i = 0; i < lattice.Length; i++)
        {
            lattice[i] = random.NextDouble();
        }

        for (int z = 0; z < terrain.CellsZ; z++)
        {
            double fz = (z + 0.5) / spacing;
            int gz = (int)fz;
            double tz = Smooth(fz - gz);
            for (int x = 0; x < terrain.CellsX; x++)
            {
                double fx = (x + 0.5) / spacing;
                int gx = (int)fx;
                double tx = Smooth(fx - gx);
                double a = lattice[gz * latticeX + gx];
                double b = lattice[gz * latticeX + gx + 1];
                double c = lattice[(gz + 1) * latticeX + gx];
                double d = lattice[(gz + 1) * latticeX + gx + 1];
                double top = a + (b - a) * tx;
                double bottom = c + (d - c) * tx;
                noise[terrain.Index(x, z)] += weight * (top + (bottom - top) * tz);
            }
        }
    }

    private static double Smooth(double t) => t * t * (3.0 - 2.0 * t);

    /// <summary>
    /// Raises the highest-noise <paramref name="coverage"/> share of walkable cells to level 1, then
    /// each next level from the highest cells of a fresh noise field among the cells of the level
    /// below that keep a terrace of it all round, taking <see cref="MapGenerationRules.UpperLevelShare"/> of that level's cells. Every level is opened so
    /// it has no slivers.
    /// </summary>
    private static int[] RaiseLevels(MapTerrain terrain, MapRandom random, int levels, double coverage, MapGenerationRules rules, float openMiddle)
    {
        int terraceCost = (int)SimMath.Round(rules.TerraceWidth * GroundDistanceField.StraightCost / MapTerrain.CellSize);
        int[] level = new int[terrain.CellCount];
        bool[] below = new bool[terrain.CellCount];
        int belowCount = 0;
        for (int i = 0; i < below.Length; i++)
        {
            below[i] = terrain.IsWalkable(i);
            if (below[i])
            {
                belowCount++;
            }
        }

        double share = coverage;
        for (int k = 1; k <= levels; k++)
        {
            bool[] eligible = below;
            if (k == 1 && openMiddle > 0f)
            {
                eligible = [.. below.Select((isWalkable, cell) => isWalkable && SimMath.LengthSquared(FromMiddle(terrain, cell)) > openMiddle * openMiddle)];
            }
            else if (k > 1)
            {
                bool[] lower = below;
                int[] fromLower = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, i => !lower[i], borderIsSource: true);
                eligible = new bool[below.Length];
                for (int i = 0; i < eligible.Length; i++)
                {
                    eligible[i] = below[i] && fromLower[i] > terraceCost;
                }
            }

            // A fresh field per level sets each plateau off-centre on the one below, leaving a wide
            // terrace on some side where its Ramp fits.
            double[] noise = Noise(terrain, rules.ElevationFeatureSize, random);
            bool[] mask = Open(terrain, TopShare(noise, eligible, (int)(share * belowCount)), rules.PlateauOpeningCells * GroundDistanceField.StraightCost);
            int count = 0;
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i])
                {
                    continue;
                }

                level[i] = k;
                count++;
            }

            if (count == 0)
            {
                break;
            }

            below = mask;
            belowCount = count;
            share = rules.UpperLevelShare;
        }

        return level;
    }

    private static Vector2 FromMiddle(MapTerrain terrain, int cell) =>
        new Vector2(terrain.XOf(cell) + 0.5f - (terrain.CellsX * 0.5f), terrain.ZOf(cell) + 0.5f - (terrain.CellsZ * 0.5f)) * MapTerrain.CellSize;

    /// <summary>The <paramref name="count"/> eligible cells with the highest noise (ties broken by cell order).</summary>
    private static bool[] TopShare(double[] noise, bool[] eligible, int count)
    {
        List<int> cells = new();
        for (int i = 0; i < eligible.Length; i++)
        {
            if (eligible[i])
            {
                cells.Add(i);
            }
        }

        cells.Sort((a, b) => noise[a] == noise[b] ? a.CompareTo(b) : noise[b].CompareTo(noise[a]));
        bool[] top = new bool[eligible.Length];
        for (int i = 0; i < SimMath.Min(count, cells.Count); i++)
        {
            top[cells[i]] = true;
        }

        return top;
    }

    /// <summary>Morphological opening: erode by <paramref name="radiusCost"/>, then grow back by the same.</summary>
    internal static bool[] Open(MapTerrain terrain, bool[] mask, int radiusCost)
    {
        int[] toOutside = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, i => !mask[i], borderIsSource: true);
        int[] toCore = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, i => toOutside[i] > radiusCost, borderIsSource: false);
        bool[] opened = new bool[mask.Length];
        for (int i = 0; i < mask.Length; i++)
        {
            opened[i] = mask[i] && toCore[i] <= radiusCost;
        }

        return opened;
    }

    /// <summary>Areas smaller than <paramref name="minArea"/> cells take the level most of their border meets.</summary>
    private static void MergeSmallAreas(MapTerrain terrain, int minArea)
    {
        for (int pass = 0; pass < MaxSmallAreaPasses; pass++)
        {
            var areas = LevelAreas.Compute(terrain);
            bool changed = false;
            for (int area = 0; area < areas.Count; area++)
            {
                if (areas.Size(area) >= minArea)
                {
                    continue;
                }

                int target = areas.MostCommonNeighbourLevel(terrain, area);
                if (target < 0)
                {
                    continue;
                }

                foreach (int cell in areas.Cells(area))
                {
                    terrain.SetLevel(cell, target);
                }

                changed = true;
            }

            if (!changed)
            {
                return;
            }
        }
    }
}
