using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>A match made on a Map starts every Side with its opening Workers round its HQ.</summary>
public sealed class OpeningWorkersTests
{
    private const int Seed = 4242;

    private static Match Create(int? startingWorkers = null)
    {
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.Default, Seed, TestMapRules.Shipped()).Map
            ?? throw new InvalidOperationException("No Map.");
        MatchStartSettings start = new(MatchFormat.OneVsOne, Seed) { Map = map, StartingWorkers = startingWorkers };
        return new Match(start, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
    }

    [Fact]
    public void EverySideStartsWithTheRulesWorkersCloseToItsHqAfterTheDeposits()
    {
        Match match = Create();
        int expected = match.Definitions.Rules.StartingWorkers;
        Assert.True(expected > 0);

        foreach (SideId side in MatchFormats.Sides(MatchFormat.OneVsOne))
        {
            RobotState[] workers = [.. match.Robots.Where(robot => robot.Side == side)];
            Assert.Equal(expected, workers.Length);
            Assert.All(workers, worker => Assert.NotNull(worker.Gathering));
            Assert.All(workers, worker => Assert.Equal(match.GroundHeightAt(worker.Position), worker.Position.Y));
            BuildingState hq = match.GetBuilding(match.StartingHqOf(side));
            Assert.All(workers, worker => Assert.InRange(Vector2.Distance(
                new Vector2(worker.Position.X, worker.Position.Z), new Vector2(hq.Position.X, hq.Position.Z)), 1f, 12f));
        }

        int lastDeposit = match.Deposits.Max(deposit => deposit.Id.Value);
        Assert.All(match.Robots, robot => Assert.True(robot.Id.Value > lastDeposit));
    }

    [Fact]
    public void TheMatchSettingsCanStartWithNone()
    {
        Assert.Empty(Create(startingWorkers: 0).Robots);
    }
}
