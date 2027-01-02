using System;
using System.Collections.Generic;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Places the Ramps of an elevated <see cref="MapTerrain"/> (#106). Every raised area gets Ramps
/// down to areas one level below: one per stretch of Cliff edge around it, at least one, at random
/// places a minimum gap apart, as many as fit (#114). Then more Ramps join any
/// groups of areas a ground path still can't cross between. A Ramp runs straight down from the
/// upper area onto the level below (cutting a notch into the Cliff edge where it has to), with
/// flat landings at both ends and room from other Ramps. A raised area
/// with no room for its Ramp is lowered one level; when groups are left that no Ramp can join, the
/// smallest area bordering another group takes the level most of its border meets. Then the Ramps
/// are planned again.
/// </summary>
internal static class RampPlanner
{
    private const int MaxRounds = 64;

    public static bool TryConnect(MapTerrain terrain, MapGenerationRules rules, MapRandom random, Func<MapRamp, bool>? isBarred = null)
    {
        for (int round = 0; round < MaxRounds; round++)
        {
            terrain.ClearRamps();
            var areas = LevelAreas.Compute(terrain);
            UnionFind groups = new(areas.Count);
            int stuck = PlaceDownRamps(terrain, rules, random, areas, groups, isBarred);
            if (stuck >= 0)
            {
                SetLevel(terrain, areas, stuck, areas.Level(stuck) - 1);
                continue;
            }

            int cutOff = JoinGroups(terrain, rules, random, areas, groups, isBarred);
            if (cutOff == Joined)
            {
                return true;
            }

            if (cutOff < 0)
            {
                return false;
            }

            SetLevel(terrain, areas, cutOff, areas.MostCommonNeighbourLevel(terrain, cutOff));
        }

        return false;
    }

    private const int Joined = -1;
    private const int NothingToMerge = -2;

    private static void SetLevel(MapTerrain terrain, LevelAreas areas, int area, int level)
    {
        foreach (int cell in areas.Cells(area))
        {
            terrain.SetLevel(cell, level);
        }
    }

    /// <summary>Gives every raised area its Ramps down; returns an area with no room for one, or <see cref="Joined"/>.</summary>
    private static int PlaceDownRamps(MapTerrain terrain, MapGenerationRules rules, MapRandom random, LevelAreas areas, UnionFind groups, Func<MapRamp, bool>? isBarred)
    {
        float gapSqr = rules.RampMinGap * rules.RampMinGap;
        for (int area = 0; area < areas.Count; area++)
        {
            int level = areas.Level(area);
            if (level == 0)
            {
                continue;
            }

            List<Site> sites = Sites(terrain, rules, areas, area, bottom => areas.Level(bottom) == level - 1, isBarred);
            if (sites.Count == 0)
            {
                return area;
            }

            // Keep the Ramps that fit; only a missing first one changes the terrain.
            int wanted = WantedRamps(terrain, areas, area, rules.CliffEdgePerRamp);
            for (int placed = 0; placed < wanted && sites.Count > 0; placed++)
            {
                Site site = random.Pick(sites);
                Add(terrain, groups, site);
                sites.RemoveAll(other => other.CentreDistanceSquared(site) < gapSqr || NearOtherRamp(terrain, rules, other.Ramp));
            }
        }

        return Joined;
    }

    /// <summary>One Ramp per <paramref name="cliffEdgePerRamp"/> metres of Cliff down from the area's edge, at least one.</summary>
    private static int WantedRamps(MapTerrain terrain, LevelAreas areas, int area, float cliffEdgePerRamp)
    {
        int level = areas.Level(area);
        int sides = 0;
        foreach (int cell in areas.Cells(area))
        {
            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            sides += IsBelow(x - 1, z) + IsBelow(x + 1, z) + IsBelow(x, z - 1) + IsBelow(x, z + 1);
        }

        int IsBelow(int x, int z) => terrain.IsWalkable(x, z) && terrain.LevelAt(terrain.Index(x, z)) < level ? 1 : 0;

        double ramps = SimMath.Round(sides * MapTerrain.CellSize / cliffEdgePerRamp, MidpointRounding.AwayFromZero);
        return SimMath.Max(1, (int)ramps);
    }

    /// <summary>
    /// Adds Ramps between groups of areas until a ground path joins them all. Returns
    /// <see cref="Joined"/>, or, when no Ramp can join what's left, the smallest area that borders
    /// another group (to be merged into its surroundings), or <see cref="NothingToMerge"/>.
    /// </summary>
    private static int JoinGroups(MapTerrain terrain, MapGenerationRules rules, MapRandom random, LevelAreas areas, UnionFind groups, Func<MapRamp, bool>? isBarred)
    {
        while (groups.Count > 1)
        {
            List<Site> bridges = new();
            for (int area = 0; area < areas.Count; area++)
            {
                int level = areas.Level(area);
                if (level == 0)
                {
                    continue;
                }

                int top = area;
                bridges.AddRange(Sites(terrain, rules, areas, area,
                    bottom => areas.Level(bottom) == level - 1 && groups.Find(bottom) != groups.Find(top), isBarred));
            }

            if (bridges.Count == 0)
            {
                return SmallestAreaBetweenGroups(terrain, areas, groups);
            }

            Add(terrain, groups, random.Pick(bridges));
        }

        return Joined;
    }

    private static int SmallestAreaBetweenGroups(MapTerrain terrain, LevelAreas areas, UnionFind groups)
    {
        int best = NothingToMerge;
        for (int area = 0; area < areas.Count; area++)
        {
            if (best >= 0 && areas.Size(area) >= areas.Size(best))
            {
                continue;
            }

            if (BordersOtherGroup(terrain, areas, groups, area))
            {
                best = area;
            }
        }

        return best;
    }

    private static bool BordersOtherGroup(MapTerrain terrain, LevelAreas areas, UnionFind groups, int area)
    {
        int group = groups.Find(area);
        foreach (int cell in areas.Cells(area))
        {
            int x = terrain.XOf(cell);
            int z = terrain.ZOf(cell);
            foreach ((int nx, int nz) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
            {
                if (!terrain.InGrid(nx, nz))
                {
                    continue;
                }

                int other = areas.AreaOf(terrain.Index(nx, nz));
                if (other >= 0 && groups.Find(other) != group)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Add(MapTerrain terrain, UnionFind groups, Site site)
    {
        terrain.AddRamp(site.Ramp);
        groups.Union(site.TopArea, site.BottomArea);
    }

    /// <summary>Every place a Ramp can run down off <paramref name="area"/> onto an area <paramref name="acceptBottom"/> accepts.</summary>
    private static List<Site> Sites(MapTerrain terrain, MapGenerationRules rules, LevelAreas areas, int area, Func<int, bool> acceptBottom, Func<MapRamp, bool>? isBarred)
    {
        List<Site> sites = new();
        int length = SimMath.Max(1, rules.RampLength);
        int width = SimMath.Max(1, rules.RampWidth);
        (int X, int Z)[] downhill = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        foreach (int top in areas.Cells(area))
        {
            int tx = terrain.XOf(top);
            int tz = terrain.ZOf(top);
            foreach ((int dx, int dz) in downhill)
            {
                // The Ramp ends on the lower area; it may cut back into the upper area's edge.
                int lx = tx + dx * (length + 1);
                int lz = tz + dz * (length + 1);
                if (!terrain.InGrid(lx, lz))
                {
                    continue;
                }

                int bottom = areas.AreaOf(terrain.Index(lx, lz));
                if (bottom < 0 || bottom == area || !acceptBottom(bottom))
                {
                    continue;
                }

                (int px, int pz) = (SimMath.Abs(dz), SimMath.Abs(dx));
                if (!Fits(terrain, areas, area, bottom, tx, tz, dx, dz, px, pz, length, width, rules.RampLandingCells))
                {
                    continue;
                }

                MapRamp ramp = ToRamp(areas.Level(bottom), tx, tz, dx, dz, px, pz, length, width);
                if (!NearOtherRamp(terrain, rules, ramp) && isBarred?.Invoke(ramp) != true)
                {
                    sites.Add(new Site(ramp, area, bottom));
                }
            }
        }

        return sites;
    }

    private static bool Fits(
        MapTerrain terrain, LevelAreas areas, int topArea, int bottomArea,
        int tx, int tz, int dx, int dz, int px, int pz, int length, int width, int landingCells)
    {
        for (int j = 0; j < width; j++)
        {
            // The high end and a landing row behind it stand on the upper area.
            for (int i = -landingCells + 1; i <= 0; i++)
            {
                if (!InArea(terrain, areas, topArea, tx + dx * i + px * j, tz + dz * i + pz * j))
                {
                    return false;
                }
            }

            // The Ramp runs over the lower area, or cuts into the upper area's edge.
            for (int i = 1; i <= length; i++)
            {
                int x = tx + dx * i + px * j;
                int z = tz + dz * i + pz * j;
                if (!InArea(terrain, areas, bottomArea, x, z) && !InArea(terrain, areas, topArea, x, z))
                {
                    return false;
                }
            }

            // Its low end opens onto landing rows of the lower area.
            for (int i = length + 1; i <= length + landingCells; i++)
            {
                if (!InArea(terrain, areas, bottomArea, tx + dx * i + px * j, tz + dz * i + pz * j))
                {
                    return false;
                }
            }
        }

        // Beside the Ramp: either of the two levels it joins, or ground nobody walks on; never a
        // third level or another Ramp.
        int topLevel = areas.Level(topArea);
        int bottomLevel = areas.Level(bottomArea);
        for (int i = 1; i <= length; i++)
        {
            for (int j = -1; j <= width; j += width + 1)
            {
                int x = tx + dx * i + px * j;
                int z = tz + dz * i + pz * j;
                if (!terrain.IsWalkable(x, z))
                {
                    continue;
                }

                int side = terrain.Index(x, z);
                int sideLevel = terrain.LevelAt(side);
                if (terrain.IsRamp(side) || (sideLevel != bottomLevel && sideLevel != topLevel))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool InArea(MapTerrain terrain, LevelAreas areas, int area, int x, int z)
    {
        if (!terrain.InGrid(x, z))
        {
            return false;
        }

        int index = terrain.Index(x, z);
        return !terrain.IsRamp(index) && areas.AreaOf(index) == area;
    }

    private static bool NearOtherRamp(MapTerrain terrain, MapGenerationRules rules, MapRamp ramp)
    {
        if (terrain.Ramps.Count == 0)
        {
            return false;
        }

        Vector3 centre = terrain.CellCenter(ramp.MinX, ramp.MinZ)
            + new Vector3((ramp.SizeX - 1) * 0.5f, 0f, (ramp.SizeZ - 1) * 0.5f) * MapTerrain.CellSize;
        return terrain.IsNearRamp(centre, ramp.SizeX * 0.5f, ramp.SizeZ * 0.5f, rules.RampSpacing);
    }

    /// <summary>The Ramp running <paramref name="length"/> cells downhill (dx, dz) off top cell (tx, tz).</summary>
    private static MapRamp ToRamp(int lowLevel, int tx, int tz, int dx, int dz, int px, int pz, int length, int width)
    {
        int x0 = tx + dx;
        int z0 = tz + dz;
        int x1 = tx + dx * length + px * (width - 1);
        int z1 = tz + dz * length + pz * (width - 1);
        RampUphill uphill = (dx, dz) switch
        {
            (1, 0) => RampUphill.MinusX,
            (-1, 0) => RampUphill.PlusX,
            (0, 1) => RampUphill.MinusZ,
            _ => RampUphill.PlusZ
        };
        return new MapRamp(lowLevel, SimMath.Min(x0, x1), SimMath.Min(z0, z1), SimMath.Abs(x1 - x0) + 1, SimMath.Abs(z1 - z0) + 1, uphill);
    }

    /// <summary>A possible Ramp and the two areas it would join.</summary>
    private sealed record Site(MapRamp Ramp, int TopArea, int BottomArea)
    {
        public float CentreDistanceSquared(Site other)
        {
            float ax = Ramp.MinX + Ramp.SizeX * 0.5f;
            float az = Ramp.MinZ + Ramp.SizeZ * 0.5f;
            float bx = other.Ramp.MinX + other.Ramp.SizeX * 0.5f;
            float bz = other.Ramp.MinZ + other.Ramp.SizeZ * 0.5f;
            return (ax - bx) * (ax - bx) + (az - bz) * (az - bz);
        }
    }

    /// <summary>Disjoint sets of areas joined by Ramps.</summary>
    private sealed class UnionFind
    {
        private readonly int[] _parent;

        public UnionFind(int count)
        {
            _parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                _parent[i] = i;
            }

            Count = count;
        }

        public int Count { get; private set; }

        public int Find(int a)
        {
            while (_parent[a] != a)
            {
                _parent[a] = _parent[_parent[a]];
                a = _parent[a];
            }

            return a;
        }

        public void Union(int a, int b)
        {
            int ra = Find(a);
            int rb = Find(b);
            if (ra == rb)
            {
                return;
            }

            _parent[SimMath.Max(ra, rb)] = SimMath.Min(ra, rb);
            Count--;
        }
    }
}
