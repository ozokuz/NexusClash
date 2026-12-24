using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Placement: a side-effect-free check with a reason for each refusal, and an order that charges Goods and blocks the navmesh.</summary>
public sealed class PlacementTests
{
    private static readonly Vector3 _open = new(6f, 0f, 6f);

    [Fact]
    public void OpenGroundIsAccepted()
    {
        Match match = TestMatches.OnFlatGround();

        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestMatches.Station, _open);

        // The 3 by 3 Station snaps to the Build grid cells nearest the point.
        Assert.Equal(PlacementRejection.None, check.Rejection);
        Assert.Equal(new Vector3(6.5f, 0f, 6.5f), check.Position);
        Assert.Equal(new BuildPlacement(21, 21), check.Placement);
    }

    [Fact]
    public void CheckingChangesNoState()
    {
        Match match = TestMatches.OnGeneratedMap();
        ulong before = match.ComputeStateHash();
        int navigation = match.Pathfinder.NavigationVersion;

        for (int i = 0; i < 20; i++)
        {
            match.CheckPlacement(SideId.Cyan, TestMatches.Station, new Vector3(i * 3f - 30f, 0f, i * 2f - 20f));
        }

        Assert.Equal(before, match.ComputeStateHash());
        Assert.Equal(navigation, match.Pathfinder.NavigationVersion);
    }

    [Fact]
    public void AnUnknownOrUnbuildableDefinitionIsRefused()
    {
        Match match = TestMatches.OnFlatGround();

        Assert.Equal(PlacementRejection.InvalidBuildingType, match.CheckPlacement(SideId.Cyan, new DefinitionId("castle"), _open).Rejection);
    }

    [Fact]
    public void TheLimitPerSideCountsConstructionSites()
    {
        Match match = TestMatches.OnFlatGround();
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Turret, _open, 1).Succeeded);

        Assert.Equal(PlacementRejection.BuildingLimitReached, match.CheckPlacement(SideId.Cyan, TestMatches.Turret, new Vector3(-8f, 0f, -8f)).Rejection);
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Orange, TestMatches.Turret, new Vector3(-8f, 0f, -8f)).Rejection);
    }

    [Fact]
    public void ASecondHqMayBePlacedButNotAThirdWhileTheSecondIsStillASite()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-10f, 0f, -10f));

        Assert.True(TestMatches.Place(match, SideId.Cyan, TestMatches.Hq, new Vector3(8f, 0f, -8f), 1).Succeeded);

        Assert.Equal(PlacementRejection.BuildingLimitReached, match.CheckPlacement(SideId.Cyan, TestMatches.Hq, new Vector3(8f, 0f, 8f)).Rejection);
    }

    [Fact]
    public void OutsideTheMapIsRefused()
    {
        Match match = TestMatches.OnGeneratedMap();

        Assert.Equal(PlacementRejection.OutOfBounds, match.CheckPlacement(SideId.Cyan, TestMatches.Station, new Vector3(5000f, 0f, 0f)).Rejection);
    }

    [Fact]
    public void FogRobotsBuildingsDepositsAndObstaclesEachRefuse()
    {
        Match fogged = TestMatches.OnFlatGround(fogOfWar: true);
        Assert.Equal(PlacementRejection.InFogOfWar, fogged.CheckPlacement(SideId.Cyan, TestMatches.Station, _open).Rejection);

        Match match = TestMatches.OnFlatGround();

        EntityId robot = match.SpawnRobot(SideId.Orange, TestMatches.Worker, _open);
        Assert.Equal(PlacementRejection.BlockedByRobot, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _open).Rejection);
        TestDamage.Destroy(match, robot, from: _open + new Vector3(0f, 0f, -6f));

        match.AddBuilding(SideId.Orange, TestMatches.Station, _open + new Vector3(2f, 0f, 0f));
        Assert.Equal(PlacementRejection.BlockedByBuilding, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _open).Rejection);

        Vector3 elsewhere = new(-6f, 0f, -6f);
        match.AddDeposit(RawResourceType.Wood, elsewhere + new Vector3(1.5f, 0f, 0f), 10);
        Assert.Equal(PlacementRejection.BlockedByDeposit, match.CheckPlacement(SideId.Cyan, TestMatches.Station, elsewhere).Rejection);

        Vector3 third = new(-6f, 0f, 8f);
        Match rocky = OnMapWithRock(new GeneratedObstacle(third + new Vector3(2f, 0f, 0f), new Vector3(1f, 1f, 1f)));
        Assert.Equal(PlacementRejection.BlockedByObstacle, rocky.CheckPlacement(SideId.Cyan, TestMatches.Station, third).Rejection);
    }

    /// <summary>A match on an authored 64 m flat Map holding <paramref name="rock"/>, its HQs in two far corners.</summary>
    private static Match OnMapWithRock(GeneratedObstacle rock)
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        GeneratedMap map = new(
            new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-24f, 0f, -24f), new Vector3(24f, 0f, 24f),
            System.Array.Empty<GeneratedCluster>(), obstacles: [rock]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 1) { Map = map, FogOfWar = false, StartingWorkers = 0 };
        return new Match(settings, TestMatches.Definitions(), new DotRecastPathfinder(terrain));
    }

    [Fact]
    public void AnEnemyRobotHiddenJustPastTheFootprintIsNotRevealedByTheCheck()
    {
        // The footprint is in sight, the enemy's clearance ring reaches it from the fog: the answer
        // must be the one the placing Side would get if the enemy weren't there.
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        Vector3 worker = new(-12f, 0f, 0f);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, worker);
        Vector3 center = worker + new Vector3(8.5f, 0f, 0f);
        match.Fog.Refresh();
        PlacementRejection withoutEnemy = match.CheckPlacement(SideId.Cyan, TestMatches.Station, center).Rejection;

        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Worker, center + new Vector3(1.9f, 0f, 1f));
        match.Fog.Refresh();

        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, enemy));
        // The enemy's own Side, which sees it, has it step off: it stands in the clearance ring.
        Assert.Equal([enemy], match.CheckPlacement(SideId.Orange, TestMatches.Station, center).RobotsToMove);
        Assert.Equal(withoutEnemy, match.CheckPlacement(SideId.Cyan, TestMatches.Station, center).Rejection);
    }

    [Fact]
    public void AHiddenBuildingJustPastTheFootprintDoesNotChangeThePlaceOrdersAnswer()
    {
        // The hidden Station's navmesh cut reaches past its edge toward the footprint; the order must
        // still answer as the placing Side's view does, never with unbuildable ground.
        Match match = TestMatches.OnFlatGround(fogOfWar: true);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500));
        Vector3 worker = new(-12f, 0f, 0f);
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, worker);
        Vector3 center = worker + new Vector3(8.5f, 0f, 0f);
        EntityId enemy = match.AddBuilding(SideId.Orange, TestMatches.Station, center + new Vector3(4.2f, 0f, 0f));
        match.Fog.Refresh();

        Assert.False(match.Fog.HasDiscovered(SideId.Cyan, enemy));
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Station, center).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Place(match, SideId.Cyan, TestMatches.Station, center).Rejection);
    }

    [Fact]
    public void ADepletedDepositNoLongerBlocks()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId deposit = match.AddDeposit(RawResourceType.Wood, _open, 5);

        match.ExtractFromDeposit(deposit, 5);
        // Its footprint leaves the navmesh with the tick's other removals.
        match.Step();

        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _open).Rejection);
    }

    [Fact]
    public void UnaffordablePlacementIsRefusedAndChargesNothing()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(10, 0));

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open, 7);

        Assert.Equal(OrderOutcome.Refuse(new OrderTag(7), MatchOrderKind.PlaceBuilding, OrderRejection.NotAffordable), outcome);
        Assert.Equal(ShippedGoods.Of(10, 0), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Empty(match.Buildings);
    }

    [Fact]
    public void AcceptedPlacementChargesGoodsStartsASiteAndBlocksThePathfinder()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3 from = new(0f, 0f, 6f);
        Vector3 to = new(12f, 0f, 6f);
        float straight = Length(match.Pathfinder.FindPath(from, to));

        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, TestMatches.Station, _open, 3);

        Assert.True(outcome.Succeeded);
        Assert.Equal(new OrderTag(3), outcome.Tag);
        BuildingState site = match.GetBuilding(outcome.Created);
        Assert.True(site.IsUnderConstruction);
        Assert.Equal(0f, site.ConstructionElapsed);
        Assert.Equal(ShippedGoods.Of(150, 100), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.True(match.Pathfinder.Footprints.ContainsKey(site.Id));
        Assert.True(Length(match.Pathfinder.FindPath(from, to)) > straight + 0.1f);
        Assert.Equal(PlacementRejection.BlockedByBuilding, match.CheckPlacement(SideId.Orange, TestMatches.Station, _open).Rejection);
    }

    [Fact]
    public void TheMapsHqsComeFirstInSeatOrder()
    {
        Match match = TestMatches.OnGeneratedMap();

        Assert.Equal(new EntityId(1), match.StartingHqOf(SideId.Cyan));
        Assert.Equal(new EntityId(2), match.StartingHqOf(SideId.Orange));
        Assert.Equal(match.Map!.PlayerHq, match.GetBuilding(new EntityId(1)).Position);
        Assert.Equal(1, TestMatches.FinishedHqsOf(match, SideId.Cyan));
        Assert.Equal(PlacementRejection.BlockedByBuilding, match.CheckPlacement(SideId.Cyan, TestMatches.Station, match.Map.PlayerHq).Rejection);
    }

    internal static float Length(NavPath path)
    {
        float length = 0f;
        for (int i = 1; i < path.Corners.Count; i++)
        {
            length += Vector3.Distance(path.Corners[i - 1], path.Corners[i]);
        }

        return length;
    }
}
