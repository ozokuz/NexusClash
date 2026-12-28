using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// Placement on the Build grid (ADR 0014): a place-building order names the footprint's lowest cell
/// and a quarter turn, buildings may stand flush, and the Ramp and Unit checks still refuse.
/// </summary>
public sealed class BuildGridPlacementTests
{
    [Fact]
    public void APlaceOrderPutsTheSiteOnTheCellsItNames()
    {
        // 32 m of flat ground: cell (0, 0) starts at (-16, -16).
        Match match = TestMatches.OnFlatGround();

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(20, 18, BuildRotation.Deg0));

        Assert.True(outcome.Succeeded);
        BuildingState site = match.GetBuilding(outcome.Created);
        Assert.Equal(new Vector3(5.5f, 0f, 3.5f), site.Position);
        Assert.Equal(new Vector2(3f, 3f), site.Footprint);
    }

    [Fact]
    public void BuildingsMayStandFlushButNotShareACell()
    {
        Match match = TestMatches.OnFlatGround();
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(20, 18)).Succeeded);

        OrderOutcome overlapping = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(22, 18));
        OrderOutcome flush = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(23, 18));

        Assert.Equal(OrderRejection.BlockedByBuilding, overlapping.Rejection);
        Assert.True(flush.Succeeded);
        Assert.Equal(new Vector3(8.5f, 0f, 3.5f), match.GetBuilding(flush.Created).Position);
    }

    [Fact]
    public void AQuarterTurnTurnsTheFootprintOnTheGrid()
    {
        Match match = TestMatches.OnFlatGround();

        // The Shed is 4 by 2 cells; turned a quarter it covers x 10-11 and z 10-13.
        OrderOutcome turned = TestMatches.Place(match, SideId.Cyan, TestMatches.Shed, new BuildPlacement(10, 10, BuildRotation.Deg90));

        Assert.True(turned.Succeeded);
        BuildingState shed = match.GetBuilding(turned.Created);
        Assert.Equal(new BuildPlacement(10, 10, BuildRotation.Deg90), shed.Placement);
        Assert.Equal(new Vector2(2f, 4f), shed.Footprint);
        Assert.Equal(new Vector3(-5f, 0f, -4f), shed.Position);
        Assert.Equal(System.MathF.PI / 2f, shed.Yaw, 0.0001f);
        Assert.Equal(OrderRejection.BlockedByBuilding, TestMatches.Place(match, SideId.Cyan, TestMatches.Shed, new BuildPlacement(8, 13)).Rejection);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Shed, new BuildPlacement(8, 14)).Succeeded);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(12, 11)).Succeeded);
    }

    [Fact]
    public void AUnitOnTheCellsStillRefuses()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(5.5f, 0f, 3.5f));

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(20, 18));

        Assert.Equal(OrderRejection.BlockedByUnit, outcome.Rejection);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(30, 5)]
    [InlineData(5, 31)]
    [InlineData(int.MaxValue, 5)]
    [InlineData(5, int.MaxValue)]
    public void AFootprintOffTheGridIsRefused(int gridX, int gridZ)
    {
        Match match = TestMatches.OnFlatGround();

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(gridX, gridZ));

        Assert.Equal(OrderRejection.OutOfBounds, outcome.Rejection);
    }

    [Fact]
    public void ATurnThatIsNoQuarterTurnIsRefused()
    {
        Match match = TestMatches.OnFlatGround();

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, new BuildPlacement(20, 18, (BuildRotation)7));

        Assert.Equal(OrderRejection.InvalidOrder, outcome.Rejection);
        Assert.Empty(match.Buildings);
    }

    [Fact]
    public void TheMapsHqsAndDepositsStandOnWholeCells()
    {
        Match match = TestMatches.OnGeneratedMap();
        BuildGrid grid = match.BuildGrid;

        Assert.NotEmpty(match.Buildings);
        foreach (BuildingState hq in match.Buildings)
        {
            Vector3 center = grid.CenterOf(match.Definitions.GetBuilding(hq.Definition), hq.Placement);
            Assert.Equal(center.X, hq.Position.X);
            Assert.Equal(center.Z, hq.Position.Z);
            Assert.Equal(new Vector3(hq.Position.X, 0f, hq.Position.Z), match.Map!.GetHqPosition(hq.Side) with { Y = 0f });
        }
    }

    [Theory]
    [InlineData(4242, 0)]
    [InlineData(17, 0)]
    [InlineData(101, 2)]
    [InlineData(303, 2)]
    public void EveryDepositCoversTwoByTwoWholeCells(int seed, int elevationLevels)
    {
        MapSettings settings = TestMapSettings.Standard(MapShape.Square, 112, 112) with { ElevationLevels = elevationLevels, ElevationCoverage = 40 };
        GeneratedMap map = TestMaps.Generate(settings, seed, TestMapRules.Shipped()).Map
            ?? throw new System.InvalidOperationException($"Seed {seed} made no Map.");
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, seed) { Map = map }, TestMatches.Definitions(), TestMaps.Pathfinder(map.Terrain));

        Assert.Equal(new Vector2(2f, 2f), match.Settings.ClusterDepositFootprint);
        Assert.NotEmpty(match.Deposits);
        foreach (DepositState deposit in match.Deposits)
        {
            AssertCoversWholeCells(match.BuildGrid, deposit.Position, match.Settings.ClusterDepositFootprint);
        }
    }

    [Fact]
    public void AnAddedDepositSnapsOntoTheNearestCellCorner()
    {
        // 32 m of flat ground: cell corners sit on whole metres.
        Match match = TestMatches.OnFlatGround();

        EntityId id = match.AddDeposit(ShippedGoods.Wood, new Vector3(3.4f, 0f, -2.7f), 10);

        DepositState deposit = match.GetDeposit(id);
        Assert.Equal(new Vector3(3f, 0f, -3f), deposit.Position);
        AssertCoversWholeCells(match.BuildGrid, deposit.Position, match.Settings.ClusterDepositFootprint);
    }

    private static void AssertCoversWholeCells(BuildGrid grid, Vector3 center, Vector2 footprint)
    {
        float minX = (center.X - footprint.X * 0.5f - grid.Origin.X) / BuildGrid.CellSize;
        float minZ = (center.Z - footprint.Y * 0.5f - grid.Origin.Y) / BuildGrid.CellSize;
        Assert.Equal(System.MathF.Round(minX), minX, 0.0001f);
        Assert.Equal(System.MathF.Round(minZ), minZ, 0.0001f);
        Assert.Equal(2f, footprint.X / BuildGrid.CellSize);
        Assert.Equal(2f, footprint.Y / BuildGrid.CellSize);
    }
}
