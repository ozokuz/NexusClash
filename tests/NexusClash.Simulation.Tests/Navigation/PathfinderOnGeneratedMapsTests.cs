using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Navigation;

/// <summary>
/// The pathfinder built from generated Maps: every HQ reaches every other HQ over the navmesh, on
/// every Shape, Flat and Elevated (where the path must climb Ramps), with Obstacles.
/// </summary>
public sealed class PathfinderOnGeneratedMapsTests
{
    private static readonly MapSettings[] _settings =
    {
        TestMapSettings.Default,
        TestMapSettings.Standard(MapShape.Round, 112, 112),
        TestMapSettings.Standard(MapShape.Hourglass, 112, 144),
        TestMapSettings.Standard(MapShape.Irregular, 112, 112) with { ObstacleDensity = 60, ObstacleBias = 50 },
        TestMapSettings.Standard(MapShape.Rectangle, 144, 112) with { ElevationLevels = 2, ElevationCoverage = 40 },
        TestMapSettings.Standard(MapShape.Square, 128, 128) with { ElevationLevels = 3, ElevationCoverage = 50, ObstacleDensity = 40 }
    };

    [Fact]
    public void EveryHqReachesEveryOtherHqOnGeneratedMaps()
    {
        List<(MapSettings Settings, MatchFormat Format, int Seed)> maps = new();
        foreach (MapSettings settings in _settings)
        {
            foreach (MatchFormat format in new[] { MatchFormat.OneVsOne, MatchFormat.FreeForAllFour })
            {
                int seeds = format == MatchFormat.OneVsOne ? 2 : 1;
                for (int seed = 1; seed <= seeds; seed++)
                {
                    maps.Add((settings, format, seed));
                }
            }
        }

        // Each Map is generated and its navmesh built on its own core; the checks below still run per Map.
        (MapGenerationResult Result, DotRecastPathfinder? Pathfinder)[] built = ParallelWork.Run(maps, m =>
        {
            MapGenerationResult result = MapGenerator.Generate(m.Settings, m.Seed * 7919, TestMapRules.Shipped() with { Format = m.Format });
            return (result, result.Succeeded ? new DotRecastPathfinder(result.Map.Terrain) : null);
        });

        List<string> problems = new();
        for (int m = 0; m < maps.Count; m++)
        {
            (MapSettings settings, MatchFormat format, int seed) = maps[m];
            (MapGenerationResult result, DotRecastPathfinder? pathfinder) = built[m];
            Assert.True(result.Succeeded, $"{settings.Shape} {format} seed {seed}: {result.FailureReason}");
            GeneratedMap map = result.Map;
            IReadOnlyList<SideId> sides = MatchFormats.Sides(format);
            for (int i = 0; i < sides.Count; i++)
            {
                for (int j = i + 1; j < sides.Count; j++)
                {
                    Vector3 from = map.GetHqPosition(sides[i]);
                    Vector3 to = map.GetHqPosition(sides[j]);
                    NavPath path = pathfinder!.FindPath(from, to);
                    string where = $"{settings.Shape} levels {settings.ElevationLevels} {format} seed {seed} {sides[i]}->{sides[j]}";
                    if (!path.IsComplete)
                    {
                        problems.Add($"{where}: no complete path");
                        continue;
                    }

                    Vector3 end = path.Corners[^1];
                    if (Vector2.Distance(new Vector2(end.X, end.Z), new Vector2(to.X, to.Z)) > 0.5f)
                    {
                        problems.Add($"{where}: path ends at {end}, not at the HQ {to}");
                    }
                }
            }
        }

        Assert.Empty(problems);
    }
}
