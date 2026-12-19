using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Construction: builders by Robot id, speed with diminishing returns, progress kept when builders leave (ADR 0003).</summary>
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
        for (int i = 0; i < builders; i++)
        {
            match.AssignBuilder(site, new EntityId(100 + i));
        }

        Tick(match, TickRate.TicksPerSecond);

        Assert.Equal(multiplier, match.GetBuilding(site).ConstructionElapsed, 3);
        Assert.Equal(multiplier, BuildingState.ConstructionSpeedMultiplier(builders, match.Definitions.Rules), 5);
    }

    [Fact]
    public void ASiteWithoutBuildersAtWorkKeepsItsProgress()
    {
        Match match = TestMatches.OnFlatGround();
        BuildingTestQueries nodes = new();
        match.NodeQueries = nodes;
        EntityId site = PlaceSite(match);
        EntityId robot = new(100);
        match.AssignBuilder(site, robot);
        Tick(match, TickRate.TicksPerSecond);
        float progress = match.GetBuilding(site).ConstructionElapsed;

        nodes.IdleBuilders.Add(robot);
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);

        match.ReleaseBuilder(site, robot);
        Tick(match, TickRate.TicksPerSecond);
        Assert.Equal(progress, match.GetBuilding(site).ConstructionElapsed);
        Assert.Empty(match.GetBuilding(site).Builders);
    }

    [Fact]
    public void ASiteFinishesAfterItsConstructionTimeAndLetsItsBuildersGo()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        match.AssignBuilder(site, new EntityId(100));

        Tick(match, 10 * TickRate.TicksPerSecond - 1);
        Assert.True(match.GetBuilding(site).IsUnderConstruction);
        Tick(match, 1);

        BuildingState building = match.GetBuilding(site);
        Assert.False(building.IsUnderConstruction);
        Assert.True(building.IsOperational);
        Assert.Empty(building.Builders);
        Assert.False(match.AssignBuilder(site, new EntityId(101)));
    }

    [Fact]
    public void NothingProgressesOnceTheMatchHasEnded()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId site = PlaceSite(match);
        match.AssignBuilder(site, new EntityId(100));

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
        OrderOutcome outcome = match.PlaceBuilding(new PlaceBuildingOrder(0, side, TestMatches.Station, _open));
        Assert.True(outcome.Succeeded, outcome.Rejection.ToString());
        return outcome.Created;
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
