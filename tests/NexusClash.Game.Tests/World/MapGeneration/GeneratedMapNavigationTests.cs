using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.MapGeneration;

/// <summary>
/// Property check against the real game: on generated Maps of every Shape, with Elevation,
/// Ramps and dense Obstacles, the baked navmesh (0.5 m agent radius, Deposits carved in) lets a
/// Worker of each side reach the other HQ and walk up to every Deposit, the way a Worker order
/// finds its interaction point.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class GeneratedMapNavigationTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
    }

    [TestCase(MapShape.Square, 96, 96, 0, 0, 0, 0, 11)]
    [TestCase(MapShape.Round, 96, 96, 0, 0, 45, 40, 12)]
    [TestCase(MapShape.Hourglass, 112, 112, 0, 0, 70, 80, 13)]
    [TestCase(MapShape.Irregular, 112, 112, 1, 35, 30, 50, 14)]
    [TestCase(MapShape.Rectangle, 128, 96, 2, 40, 15, 0, 15)]
    [TestCase(MapShape.Square, 112, 112, 2, 40, 70, 80, 16)]
    [TestCase(MapShape.Round, 112, 112, 2, 50, 40, 60, 17)]
    [TestCase(MapShape.Hourglass, 128, 128, 1, 40, 50, 100, 18)]
    public void BothSidesCanWalkToTheOtherHqAndToEveryDeposit(
        MapShape shape, int width, int depth, int levels, int coverage, int density, int bias, int seedBase)
    {
        MapSettings map = TestMapSettings.Standard(shape, width, depth) with
        {
            ElevationLevels = levels,
            ElevationCoverage = coverage,
            ObstacleDensity = density,
            ObstacleBias = bias
        };
        var rules = MapGenerationRules.FromConfig(MatchConfig.LoadDefault());
        List<string> problems = new();
        int generated = 0;
        for (int seed = seedBase * 100; seed < seedBase * 100 + SeedsPerCase; seed++)
        {
            // Match setup keeps Start disabled for settings and a seed that make no Map.
            if (!MapGenerator.Generate(map, seed, rules).Succeeded)
            {
                continue;
            }

            generated++;
            problems.AddRange(Unreachable(MatchSettings.Default with { Map = map, MapSeed = seed }));
            LanTestHelper.CleanupLanAndUi(_host);
            _host = null;
        }

        AssertThat(generated).IsGreater(0);
        AssertThat(string.Join("\n", problems)).IsEqual(string.Empty);
    }

    private const int SeedsPerCase = 5;

    private List<string> Unreachable(MatchSettings settings)
    {
        NexusClash.App.SceneRoutes.UseMatchSettings(settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        float reach = match.Config!.WorkerInteractionReach;
        List<string> problems = new();
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            Robot worker = FirstWorker(match, side);
            Building enemyHq = match.GetHq(side == SideId.Cyan ? SideId.Orange : SideId.Cyan)!;
            if (!RobotCommandService.TryFindInteractionPoint(worker.Mover, enemyHq, reach, out _, out _))
            {
                problems.Add($"Seed {settings.MapSeed}: {side} can't reach the other HQ.");
            }

            foreach (Deposit deposit in match.Deposits)
            {
                if (!RobotCommandService.TryFindInteractionPoint(worker.Mover, deposit, reach, out _, out _))
                {
                    problems.Add($"Seed {settings.MapSeed}: {side} can't walk up to the {deposit.ResourceType} Deposit at {deposit.GlobalPosition}.");
                }
            }
        }

        return problems;
    }

    private static Robot FirstWorker(MatchController match, SideId side)
    {
        foreach (Robot robot in match.GetRobots(side))
        {
            if (robot.Type == RobotType.Worker)
            {
                return robot;
            }
        }

        throw new System.InvalidOperationException($"{side} has no Worker.");
    }
}
