using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Lays out a Map of islands (<see cref="IslandsRecord"/>). The HQs take their places as on any Flat Map, each gets an island, and a bridge leads from each to the one in the middle. Every Side has one small island beside its own, all at the
/// same distance, and more hang on the middle where the ways of all Sides are as even as can be. Whatever is no island and no bridge lies outside the Map.
/// </summary>
internal static class BrokenLand
{
    private const int Directions = 24;

    /// <summary>The least radius of the island in the middle, in metres, when the others leave it no more room.</summary>
    private const float LeastMiddle = 8f;

    private readonly record struct Island(Vector3 Center, float Radius);

    private readonly record struct Bridge(Vector3 From, Vector3 To);

    public static bool TryShape(MapDraft draft, TimedLandRecord land, IslandsRecord islands, int[] hqs, int middle, MapRandom random, out MapFailure failure)
    {
        MapTerrain terrain = draft.Terrain;
        Vector3 center = terrain.CellCenter(middle);
        List<Island> all = [.. hqs.Select(hq => new Island(terrain.CellCenter(hq), land.HqHillRadius))];
        float room = all.Min(home => Distance(home.Center, center)) - land.HqHillRadius - islands.Gap;
        bool isTight = all.Exists(home => all.Exists(other => other != home && Distance(home.Center, other.Center) < (2f * land.HqHillRadius) + islands.Gap));
        if (room < LeastMiddle || isTight)
        {
            failure = "The islands of the HQs are too close to each other.";
            return false;
        }

        Island hub = new(center, SimMath.Min(land.MiddleHillRadius, room));
        List<Bridge> bridges = [.. all.Select(home => new Bridge(home.Center, hub.Center))];
        all.Add(hub);
        List<Island> outer = [];
        if (islands.MostOuter >= hqs.Length)
        {
            for (int side = 0; side < hqs.Length; side++)
            {
                if (BesideHome(terrain, islands, all[side], hub, all, outer, bridges) is not Island own)
                {
                    failure = "No room for a small island beside that of an HQ.";
                    return false;
                }

                outer.Add(own);
                bridges.Add(new Bridge(all[side].Center, own.Center));
            }
        }

        while (outer.Count < islands.MostOuter && BesideMiddle(terrain, islands, hub, all, outer, bridges, hqs.Length) is Island more)
        {
            outer.Add(more);
            bridges.Add(new Bridge(hub.Center, more.Center));
        }

        double[] uneven = FillNoise.Make(random, terrain.CellsX, terrain.CellsZ, 6);
        bool[] isLand = new bool[terrain.CellCount];
        foreach (Island island in all)
        {
            Cover(terrain, isLand, island, land.UnevenPercent, uneven, cell => { });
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

    /// <summary>A small island beside that of an HQ, as far from it as every other Side's, and as nearly across from the middle as there is room.</summary>
    private static Island? BesideHome(MapTerrain terrain, IslandsRecord islands, Island home, Island hub, List<Island> all, List<Island> outer, List<Bridge> bridges)
    {
        Vector2 toMiddle = Vector2.Normalize(new Vector2(hub.Center.X - home.Center.X, hub.Center.Z - home.Center.Z));
        for (int turn = Directions / 4; turn > 0; turn--)
        {
            foreach (int way in (ReadOnlySpan<int>)[turn, -turn])
            {
                if (At(home, toMiddle, way, islands) is var spot && HasRoom(terrain, islands, spot, home, all, outer, bridges))
                {
                    return spot;
                }
            }
        }

        for (int turn = (Directions / 4) + 1; turn <= Directions / 2; turn++)
        {
            foreach (int way in (ReadOnlySpan<int>)[turn, -turn])
            {
                if (At(home, toMiddle, way, islands) is var spot && HasRoom(terrain, islands, spot, home, all, outer, bridges))
                {
                    return spot;
                }
            }
        }

        return null;
    }

    /// <summary>A small island beside the one in the middle, where the furthest HQ is hardly further than the nearest.</summary>
    private static Island? BesideMiddle(MapTerrain terrain, IslandsRecord islands, Island hub, List<Island> all, List<Island> outer, List<Bridge> bridges, int homes)
    {
        Island? best = null;
        float leastUneven = float.MaxValue;
        for (int way = 0; way < Directions; way++)
        {
            Island spot = At(hub, Vector2.UnitX, way, islands);
            float[] far = [.. all.Take(homes).Select(home => Distance(home.Center, spot.Center))];
            float uneven = far.Max() - far.Min();
            if (uneven < leastUneven && HasRoom(terrain, islands, spot, hub, all, outer, bridges))
            {
                (best, leastUneven) = (spot, uneven);
            }
        }

        return best;
    }

    private static Island At(Island host, Vector2 from, int way, IslandsRecord islands)
    {
        float turn = (float)(way * 2.0 * SimMath.Pi / Directions);
        (float cos, float sin) = ((float)SimMath.Cos(turn), (float)SimMath.Sin(turn));
        Vector2 towards = new((from.X * cos) - (from.Y * sin), (from.X * sin) + (from.Y * cos));
        float away = host.Radius + islands.Gap + islands.OuterRadius;
        return new Island(host.Center + new Vector3(towards.X * away, 0f, towards.Y * away), islands.OuterRadius);
    }

    private static bool HasRoom(MapTerrain terrain, IslandsRecord islands, Island spot, Island host, List<Island> all, List<Island> outer, List<Bridge> bridges)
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
        return all.Concat(outer).All(other => other == host || (Distance(other.Center, spot.Center) >= other.Radius + spot.Radius + apart && DistanceTo(own, other.Center) >= other.Radius + apart))
            && !bridges.Exists(bridge => DistanceTo(bridge, spot.Center) < spot.Radius + apart);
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
