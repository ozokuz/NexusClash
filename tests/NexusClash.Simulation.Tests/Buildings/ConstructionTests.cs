using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Construction: Workers at work build it, speed with diminishing returns, progress kept when builders leave (ADR 0003).</summary>
public sealed class ConstructionTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(2, 1.5f)]
    [InlineData(3, 1.75f)]
    public void MoreBuildersBuildFasterWithDiminishingReturns(int builders, float multiplier)
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        Vector3[] spots = [new(8.2f, 0f, 6f), new(3.8f, 0f, 6f), new(6f, 0f, 8.2f)];
        for (int i = 0; i < builders; i++)
        {
            AddBuilder(match, site, spots[i]);
        }

        Tick(match, TickRate.TicksPerSecond);

        Assert.Equal(multiplier, match.GetBuilding(site).ConstructionElapsed, 3);
        Assert.Equal(multiplier, BuildingState.ConstructionSpeedMultiplier(builders, match.Definitions.Rules), 5);
    }

    [Fact]
    public void ASiteWithoutBuildersAtWorkKeepsItsProgress()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        EntityId robot = AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));
        Tick(match, TickRate.TicksPerSecond);
        float progress = match.GetBuilding(site).ConstructionElapsed;
        Assert.True(progress > 0f);

        // Out of reach, the builder isn't at work.
        match.PlaceRobot(robot, new Vector3(-10f, 0f, -10f), 0f);
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);

        match.CancelWorkerOrder(robot);
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);
        Assert.Empty(match.GetBuilding(site).Builders);
    }

    [Fact]
    public void ASiteFinishesAfterItsConstructionTimeAndLetsItsBuildersGo()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));

        Tick(match, 10 * TickRate.TicksPerSecond - 1);
        Assert.True(match.GetBuilding(site).IsUnderConstruction);
        Tick(match, 1);

        BuildingState building = match.GetBuilding(site);
        Assert.False(building.IsUnderConstruction);
        Assert.True(building.IsOperational);
        Assert.Empty(building.Builders);
        Assert.Equal(WorkerOrderRejection.AlreadyComplete, match.Build(match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(8.2f, 0f, 6f)), site));
    }

    [Fact]
    public void NothingProgressesOnceTheMatchHasEnded()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        AddBuilder(match, site, new Vector3(8.2f, 0f, 6f));

        for (int i = 0; i < TickRate.TicksPerSecond; i++)
        {
            match.TickBuildingsOf(SideId.Cyan, matchEnded: true);
        }

        Assert.Equal(0f, match.GetBuilding(site).ConstructionElapsed);
    }

    [Fact]
    public void BuildingsRecoverAfterTheRecoveryDelay()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _open);
        match.DamageBuilding(station, 100);

        Tick(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(100, match.GetBuilding(station).Hp);

        // 2% of 200 HP a second.
        Tick(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(120, match.GetBuilding(station).Hp);
    }

    internal static EntityId PlaceSite(Match match, SideId side = SideId.Cyan)
    {
        OrderOutcome outcome = TestMatches.Place(match, side, TestMatches.Station, _open);
        Assert.True(outcome.Succeeded, outcome.Rejection.ToString());
        return outcome.Created;
    }

    /// <summary>A Worker of the site's Side standing in reach of it, building it.</summary>
    internal static EntityId AddBuilder(Match match, EntityId site, Vector3 at)
    {
        EntityId robot = match.SpawnRobot(match.GetBuilding(site).Side, TestMatches.Worker, at);
        Assert.Equal(WorkerOrderRejection.None, match.Build(robot, site));
        return robot;
    }

    internal static void Tick(Match match, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                match.TickBuildingsOf(side, matchEnded: false);
            }

            match.ApplyBuildingRemovals();
            match.AdvanceTick();
        }
    }
}
