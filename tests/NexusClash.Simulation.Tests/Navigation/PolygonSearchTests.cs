using System;
using System.Collections.Generic;
using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Navigation;

/// <summary><see cref="PolygonSearch"/> stands in for Detour's own search, so a match plays the same only while both find the same polygons. <see cref="NavIslands"/> must know beforehand whether they lead all the way.</summary>
public sealed class PolygonSearchTests
{
    [Fact]
    public void FindsTheSamePolygonsAsDetour()
    {
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 128, 128) with { ElevationLevels = 3, ElevationCoverage = 50, ObstacleDensity = 40 };
        GeneratedMap map = MapGenerator.Generate(settings, 7919, TestMapRules.Shipped() with { Format = MatchFormat.FreeForAllFour }).Map!;
        DotRecastPathfinder pathfinder = new(map.Terrain);
        WallIn(pathfinder, map.GetHqPosition(SideId.Orange));
        DtNavMesh navMesh = pathfinder.NavMesh;
        List<(long Ref, RcVec3f Middle)> polygons = PolygonsOf(navMesh);
        DtNavMeshQuery detour = new(navMesh);
        PolygonSearch search = new(navMesh);
        NavIslands islands = new(navMesh);
        Random random = new(1);
        long[] expected = new long[4096];
        long[] found = new long[4096];
        int incomplete = 0;
        for (int i = 0; i < 1000; i++)
        {
            (long start, RcVec3f from) = polygons[random.Next(polygons.Count)];
            (long end, RcVec3f to) = polygons[random.Next(polygons.Count)];
            detour.FindPath(start, end, from, to, new DtQueryDefaultFilter(), expected, out int count, expected.Length);

            int foundCount = search.FindPath(start, end, from, to, found);

            Assert.Equal(expected.AsSpan(0, count), found.AsSpan(0, foundCount));
            Assert.Equal(expected[count - 1] == end, islands.IslandOf(start) == islands.IslandOf(end));
            incomplete += found[foundCount - 1] == end ? 0 : 1;
        }

        // Ways that lead nowhere take steps of their own, so some must be among them.
        Assert.InRange(incomplete, 1, 500);
    }

    /// <summary>Closes a ring of footprints round <paramref name="center"/>, so its inside can't be reached.</summary>
    private static void WallIn(DotRecastPathfinder pathfinder, Vector3 center)
    {
        const float half = 6f;
        for (int i = 0; i < 4; i++)
        {
            bool isAcross = i % 2 == 0;
            float away = i < 2 ? -half : half;
            Vector3 offset = isAcross ? new Vector3(0f, 0f, away) : new Vector3(away, 0f, 0f);
            pathfinder.SetFootprint(new EntityId(i + 1), new NavFootprint(center + offset, isAcross ? new Vector2(2f * half + 1f, 1f) : new Vector2(1f, 2f * half + 1f)));
        }

        pathfinder.ApplyChanges();
    }

    private static List<(long Ref, RcVec3f Middle)> PolygonsOf(DtNavMesh navMesh)
    {
        List<(long, RcVec3f)> polygons = [];
        for (int i = 0; i < navMesh.GetMaxTiles(); i++)
        {
            DtMeshTile tile = navMesh.GetTile(i);
            for (int poly = 0; poly < (tile.data?.header.polyCount ?? 0); poly++)
            {
                long polyRef = navMesh.GetPolyRefBase(tile) | (long)poly;
                polygons.Add((polyRef, navMesh.GetPolyCenter(polyRef)));
            }
        }

        return polygons;
    }
}
