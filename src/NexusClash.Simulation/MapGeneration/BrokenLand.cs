using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Lays out a Map of islands (<see cref="IslandsRecord"/>). The HQs take their places as on any Flat Map, each gets an island, and a bridge leads from each to the one in the middle. Every Side has one small island beside its own, all at the
/// same distance, and more hang on the middle where the ways of all Sides are as even as can be. Where the Map keeps big places free, each Side and the middle have a steady island for one too. Whatever is no island and no bridge lies outside the Map.
/// </summary>
internal static class BrokenLand
{
    private const int Directions = 48;

    /// <summary>The least radius of the island in the middle, in metres, when the others leave it no more room.</summary>
    private const float LeastMiddle = 8f;

    /// <summary>What a layout without any steady island lacks; one without that of the middle lacks 1, and a whole one 0.</summary>
    private const int LacksSteady = 2;

    /// <summary>How far the near side of a steady island should be from its HQ, as a share of the way from one HQ to another; how near it may be where there is no room for that, as what comes onto it mustn't lie at the door; and by how much its bridge gets shorter from one try to the next, in metres.</summary>
    private const float SteadyWay = 0.42f;
    private const float LeastSteadyWay = 0.25f;
    private const float BridgeStep = 2f;

    private readonly record struct Island(Vector3 Center, float Radius);

    private readonly record struct Bridge(Vector3 From, Vector3 To);

    /// <summary>Everything that is laid out round the HQs: the islands that never fall, those that can, and the bridges.</summary>
    private sealed record Layout(List<Island> Firm, List<Island> Steady, List<Island> Outer, List<Bridge> Bridges);

    public static bool TryShape(MapDraft draft, TimedLandRecord land, IslandsRecord islands, int[] hqs, int middle, MapRandom random, out MapFailure failure)
    {
        MapTerrain terrain = draft.Terrain;
        if (!TryLayOut(terrain, land, islands, hqs, middle, out Layout layout, out _, out failure))
        {
            return false;
        }

        List<Bridge> bridges = layout.Bridges;
        List<Island> outer = layout.Outer;

        double[] uneven = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 6);
        bool[] isLand = new bool[terrain.CellCount];
        foreach (Island island in layout.Firm)
        {
            Cover(terrain, isLand, island, land.UnevenPercent, uneven, cell => { });
        }

        foreach (Island island in layout.Steady)
        {
            // Never smaller than it has to be for what it is there for.
            Cover(terrain, isLand, island with { Radius = island.Radius * (1f + (land.UnevenPercent / 200f)) }, land.UnevenPercent / 2, uneven, cell => { });
        }

        for (int i = 0; i < outer.Count; i++)
        {
            int mark = i + 1;
            Cover(terrain, isLand, outer[i], land.UnevenPercent, uneven, cell => terrain.SetMark(cell, mark));
        }

        bool[] isBridge = new bool[terrain.CellCount];
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            Vector3 at = terrain.CellCenter(cell);
            if (!terrain.IsWalkable(cell) || isLand[cell])
            {
                continue;
            }

            if (bridges.Exists(bridge => DistanceTo(bridge, at) <= land.WayWidth * 0.5f))
            {
                isBridge[cell] = true;
                terrain.SetMark(cell, islands.BridgeMark);
            }
            else
            {
                terrain.SetInside(cell, false);
            }
        }

        draft.PlannedHqs = hqs;
        draft.DryWays = isBridge;
        failure = MapFailure.None;
        return true;
    }

    /// <summary>How much is missing with the HQs on these sites: 0 for nothing, 1 for the steady island beside the middle, 2 for all steady ones, 3 for so much that it makes no Map.</summary>
    public static int Lacks(MapTerrain terrain, TimedLandRecord land, IslandsRecord islands, int[] hqs, int middle) => TryLayOut(terrain, land, islands, hqs, middle, out _, out int lacks, out _) ? lacks : LacksSteady + 1;

    /// <summary>Lays out as much as there is room for. What lies on the small islands matters more than what the steady ones are for, so those are left out first: that of the middle, then all.</summary>
    private static bool TryLayOut(MapTerrain terrain, TimedLandRecord land, IslandsRecord islands, int[] hqs, int middle, out Layout layout, out int lacks, out MapFailure failure)
    {
        for (lacks = islands.SteadyRadius > 0f ? 0 : LacksSteady; lacks < LacksSteady; lacks++)
        {
            if (TryLayOut(terrain, land, islands, hqs, middle, lacks, out layout, out failure))
            {
                return true;
            }
        }

        return TryLayOut(terrain, land, islands, hqs, middle, lacks, out layout, out failure);
    }

    private static bool TryLayOut(MapTerrain terrain, TimedLandRecord land, IslandsRecord islands, int[] hqs, int middle, int lacks, out Layout layout, out MapFailure failure)
    {
        Vector3 center = terrain.CellCenter(middle);
        List<Island> firm = [.. hqs.Select(hq => new Island(terrain.CellCenter(hq), land.HqHillRadius))];
        layout = new Layout(firm, [], [], []);
        float nearest = firm.Min(home => Distance(home.Center, center));
        float room = nearest - land.HqHillRadius - islands.Gap;
        bool isTight = firm.Exists(home => firm.Exists(other => other != home && Distance(home.Center, other.Center) < (2f * land.HqHillRadius) + islands.Gap));
        if (room < LeastMiddle || isTight)
        {
            failure = "The islands of the HQs are too close to each other.";
            return false;
        }

        firm.Add(new Island(center, SimMath.Min(land.MiddleHillRadius, room)));
        failure = MapFailure.None;
        if (lacks == LacksSteady)
        {
            layout = WithBridges(firm, hqs.Length);
            if (TryPutOuter(terrain, islands, hqs.Length, layout, isLast: true))
            {
                return true;
            }

            failure = "No room for a small island beside that of an HQ.";
            return false;
        }

        // The steady ones first, as they are big and have the fewest places. On whichever side of each HQ there is room, and then on the same side of all: only so there is room for everybody on a Map for four.
        foreach (int side in (ReadOnlySpan<int>)[0, 1, -1])
        {
            for (float bridge = (2f * nearest * SteadyWay) - land.HqHillRadius; bridge >= SimMath.Max(islands.Gap, (2f * nearest * LeastSteadyWay) - land.HqHillRadius); bridge -= BridgeStep)
            {
                layout = WithBridges(firm, hqs.Length);
                if (TryPutBesideHomes(terrain, islands, islands.SteadyRadius, bridge, side, hqs.Length, layout, layout.Steady)
                    && (lacks > 0 || PutBesideMiddle(terrain, islands, islands.SteadyRadius, hqs.Length, layout, layout.Steady))
                    && TryPutOuter(terrain, islands, hqs.Length, layout, isLast: false))
                {
                    return true;
                }
            }
        }

        failure = "No room for the steady islands.";
        return false;
    }

    /// <summary>The islands of the HQs and the middle, with the bridges between them and nothing else.</summary>
    private static Layout WithBridges(List<Island> firm, int homes) => new(firm, [], [], [.. firm.Take(homes).Select(home => new Bridge(home.Center, firm[homes].Center))]);

    /// <summary>Puts the small islands that can fall: one beside each HQ, and more beside the middle. Where the HQs have no room for theirs, those of the middle will do if they are enough, or on the last try any number that is everybody's.</summary>
    private static bool TryPutOuter(MapTerrain terrain, IslandsRecord islands, int homes, Layout layout, bool isLast)
    {
        bool hasOwn = islands.MostOuter >= homes && TryPutBesideHomes(terrain, islands, islands.OuterRadius, islands.Gap, 0, homes, layout, layout.Outer);
        while (layout.Outer.Count < islands.MostOuter && PutBesideMiddle(terrain, islands, islands.OuterRadius, homes, layout, layout.Outer))
        {
        }

        return hasOwn || islands.MostOuter < homes || (!isLast && layout.Outer.Count >= homes);
    }

    /// <summary>Puts one island beside that of each HQ, or none at all when one finds no room.</summary>
    /// <param name="turned">1 or -1 for the same side of every HQ, 0 for either.</param>
    private static bool TryPutBesideHomes(MapTerrain terrain, IslandsRecord islands, float radius, float bridge, int turned, int homes, Layout layout, List<Island> kind)
    {
        for (int side = 0; side < homes; side++)
        {
            if (BesideHome(terrain, islands, radius, bridge, turned, layout.Firm[side], layout.Firm[homes], layout) is not Island own)
            {
                kind.RemoveRange(kind.Count - side, side);
                layout.Bridges.RemoveRange(layout.Bridges.Count - side, side);
                return false;
            }

            kind.Add(own);
            layout.Bridges.Add(new Bridge(layout.Firm[side].Center, own.Center));
        }

        return true;
    }

    private static bool PutBesideMiddle(MapTerrain terrain, IslandsRecord islands, float radius, int homes, Layout layout, List<Island> kind)
    {
        if (BesideMiddle(terrain, islands, radius, layout.Firm[homes], layout, homes) is not Island more)
        {
            return false;
        }

        kind.Add(more);
        layout.Bridges.Add(new Bridge(layout.Firm[homes].Center, more.Center));
        return true;
    }

    /// <summary>An island beside that of an HQ, as far from it as every other Side's, and as nearly across from the middle as there is room.</summary>
    private static Island? BesideHome(MapTerrain terrain, IslandsRecord islands, float radius, float bridge, int turned, Island home, Island hub, Layout layout)
    {
        var toMiddle = Vector2.Normalize(new Vector2(hub.Center.X - home.Center.X, hub.Center.Z - home.Center.Z));
        int across = Directions / 4;
        foreach (int turn in Enumerable.Range(1, across).Reverse().Concat(Enumerable.Range(across + 1, across)))
        {
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                if (turned != -side && At(home, toMiddle, turn * side, bridge, radius) is var spot && HasRoom(terrain, islands, spot, home, layout))
                {
                    return spot;
                }
            }
        }

        return null;
    }

    /// <summary>An island beside the one in the middle, where the furthest HQ is hardly further than the nearest.</summary>
    private static Island? BesideMiddle(MapTerrain terrain, IslandsRecord islands, float radius, Island hub, Layout layout, int homes)
    {
        Island? best = null;
        float leastUneven = float.MaxValue;
        for (int way = 0; way < Directions; way++)
        {
            Island spot = At(hub, Vector2.UnitX, way, islands.Gap, radius);
            float[] far = [.. layout.Firm.Take(homes).Select(home => Distance(home.Center, spot.Center))];
            float uneven = far.Max() - far.Min();
            if (uneven < leastUneven && HasRoom(terrain, islands, spot, hub, layout))
            {
                (best, leastUneven) = (spot, uneven);
            }
        }

        return best;
    }

    private static Island At(Island host, Vector2 from, int way, float bridge, float radius)
    {
        float turn = (float)(way * 2.0 * SimMath.Pi / Directions);
        (float cos, float sin) = ((float)SimMath.Cos(turn), (float)SimMath.Sin(turn));
        Vector2 towards = new((from.X * cos) - (from.Y * sin), (from.X * sin) + (from.Y * cos));
        float away = host.Radius + bridge + radius;
        return new Island(host.Center + new Vector3(towards.X * away, 0f, towards.Y * away), radius);
    }

    private static bool HasRoom(MapTerrain terrain, IslandsRecord islands, Island spot, Island host, Layout layout)
    {
        const int around = 16;
        for (int i = 0; i < around; i++)
        {
            double turn = i * 2.0 * SimMath.Pi / around;
            if (!terrain.IsWalkableAt(spot.Center + (new Vector3((float)SimMath.Cos(turn), 0f, (float)SimMath.Sin(turn)) * spot.Radius)))
            {
                return false;
            }
        }

        // A little less than the gap to its host, as no bridge has to fit in between.
        Bridge own = new(host.Center, spot.Center);
        float apart = islands.Gap * 0.6f;
        return layout.Firm.Concat(layout.Steady).Concat(layout.Outer).All(other => other == host || (Distance(other.Center, spot.Center) >= other.Radius + spot.Radius + apart && DistanceTo(own, other.Center) >= other.Radius + apart))
            && !layout.Bridges.Exists(bridge => DistanceTo(bridge, spot.Center) < spot.Radius + apart);
    }

    private static void Cover(MapTerrain terrain, bool[] isLand, Island island, int unevenPercent, double[] uneven, Action<int> mark)
    {
        for (int cell = 0; cell < isLand.Length; cell++)
        {
            double reach = island.Radius * (1.0 + (((uneven[cell] * 2.0) - 1.0) * unevenPercent / 100.0));
            if (terrain.IsWalkable(cell) && !isLand[cell] && SimMath.DistanceSquared(island.Center, terrain.CellCenter(cell)) <= reach * reach)
            {
                isLand[cell] = true;
                mark(cell);
            }
        }
    }

    private static float Distance(Vector3 one, Vector3 other) => SimMath.Sqrt(SimMath.DistanceSquared(one, other));

    private static float DistanceTo(Bridge bridge, Vector3 place)
    {
        Vector3 along = bridge.To - bridge.From;
        float share = SimMath.Clamp(Vector3.Dot(place - bridge.From, along) / SimMath.Max(0.01f, SimMath.LengthSquared(along)), 0f, 1f);
        return Distance(place, bridge.From + (along * share));
    }
}
