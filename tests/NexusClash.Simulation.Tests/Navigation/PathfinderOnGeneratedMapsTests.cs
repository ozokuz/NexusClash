using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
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

    /// <summary>
    /// On generated Maps of every Shape, with Elevation, Ramps and dense Obstacles, a Worker of each
    /// Side finds an interaction point at the other HQ and at every Deposit, the way a Worker order does.
    /// </summary>
    [Theory]
    [InlineData(MapShape.Square, 96, 96, 0, 0, 0, 0, 11)]
    [InlineData(MapShape.Round, 96, 96, 0, 0, 45, 40, 12)]
    [InlineData(MapShape.Hourglass, 112, 112, 0, 0, 70, 80, 13)]
    [InlineData(MapShape.Irregular, 112, 112, 1, 35, 30, 50, 14)]
    [InlineData(MapShape.Rectangle, 128, 96, 2, 40, 15, 0, 15)]
    [InlineData(MapShape.Square, 112, 112, 2, 40, 70, 80, 16)]
    [InlineData(MapShape.Round, 112, 112, 2, 50, 40, 60, 17)]
    [InlineData(MapShape.Hourglass, 128, 128, 1, 40, 50, 100, 18)]
    public void WorkersReachTheOtherHqAndEveryDeposit(MapShape shape, int width, int depth, int levels, int coverage, int density, int bias, int seedBase)
    {
        MapSettings settings = TestMapSettings.Standard(shape, width, depth) with
        {
            ElevationLevels = levels,
            ElevationCoverage = coverage,
            ObstacleDensity = density,
            ObstacleBias = bias,
        };
        int[] seeds = Enumerable.Range(seedBase * 100, SeedsPerCase).ToArray();
        List<string>?[] found = ParallelWork.Run(seeds, seed => Unreachable(settings, seed));

        Assert.Contains(found, problems => problems != null);
        Assert.Empty(found.Where(problems => problems != null).SelectMany(problems => problems!));
    }

    private const int SeedsPerCase = 5;

    /// <summary>What a Worker of either Side can't reach on the Map from <paramref name="seed"/>; null when the seed makes no Map.</summary>
    private static List<string>? Unreachable(MapSettings settings, int seed)
    {
        MapGenerationResult result = MapGenerator.Generate(settings, seed, TestMapRules.Shipped());
        if (!result.Succeeded)
        {
            return null;
        }

        MatchStartSettings start = new(MatchFormat.OneVsOne, seed) { Map = result.Map };
        Match match = new(start, ShippedDefinitions.Create(), new DotRecastPathfinder(result.Map.Terrain));
        List<string> problems = new();
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            RobotState worker = match.Robots.First(robot => robot.Side == side);
            float reach = match.Definitions.GetRobot(worker.Definition).InteractionReach;
            BuildingState enemyHq = match.GetBuilding(match.StartingHqOf(side == SideId.Cyan ? SideId.Orange : SideId.Cyan));
            if (!CanWalkUpTo(match, worker.Id, enemyHq.Position, enemyHq.Footprint, reach))
            {
                problems.Add($"Seed {seed}: {side} can't reach the other HQ.");
            }

            foreach (DepositState deposit in match.Deposits)
            {
                if (!CanWalkUpTo(match, worker.Id, deposit.Position, start.DepositFootprint, reach))
                {
                    problems.Add($"Seed {seed}: {side} can't walk up to the {deposit.Good} Deposit at {deposit.Position}.");
                }
            }
        }

        return problems;
    }

    /// <summary>True when Robot <paramref name="robot"/> has a path to some spot within <paramref name="reach"/> of the edge of the <paramref name="footprint"/> at <paramref name="center"/>.</summary>
    private static bool CanWalkUpTo(Match match, EntityId robot, Vector3 center, Vector2 footprint, float reach)
    {
        const int directions = 16;
        float standoff = MathF.Min(0.65f, reach - 0.1f);
        for (int i = 0; i < directions; i++)
        {
            float angle = MathF.Tau * i / directions;
            Vector3 direction = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
            float toEdge = MathF.Min(
                MathF.Abs(direction.X) > 1e-4f ? footprint.X * 0.5f / MathF.Abs(direction.X) : float.MaxValue,
                MathF.Abs(direction.Z) > 1e-4f ? footprint.Y * 0.5f / MathF.Abs(direction.Z) : float.MaxValue);
            Vector3 candidate = center + direction * (toEdge + standoff);
            if (!match.TryValidateDestination(robot, candidate, out Vector3 sampled, out _, 1.2f))
            {
                continue;
            }

            float dx = MathF.Max(MathF.Abs(sampled.X - center.X) - footprint.X * 0.5f, 0f);
            float dz = MathF.Max(MathF.Abs(sampled.Z - center.Z) - footprint.Y * 0.5f, 0f);
            if (dx * dx + dz * dz <= (reach + 0.1f) * (reach + 0.1f))
            {
                return true;
            }
        }

        return false;
    }
}
