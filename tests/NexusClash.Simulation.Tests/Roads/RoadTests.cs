using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Roads;

/// <summary>Roads of Long Combined (#170). As in every colony, each tick also checks the Goods and the Keyframes.</summary>
public sealed class RoadTests
{
    private static readonly Vector3 _west = new(-12f, 0f, 10f);
    private static readonly Vector3 _east = new(14f, 0f, 10f);

    /// <summary>The road lies aside of the straight line, so whoever uses it has gone there for it. The enemy has no HQ to charge at, which slows nobody here.</summary>
    [Fact]
    public void EveryoneTakesARoadThatIsQuicker()
    {
        Match match = TestRoads.BeginAtOnce(changes: ["factions.clankers.Mood.Steps.1.WorkSpeed=1"]);
        TestRoads.Lay(match, RoadKind.Paved, new(-12f, 0f, 12.5f), new(14f, 0f, 12.5f));
        DefinitionId fighter = TestMatches.CombatRobot;
        EntityId friend = match.SpawnUnit(SideId.Cyan, fighter, _west);
        EntityId enemy = match.SpawnUnit(SideId.Orange, fighter, _west + new Vector3(0f, 0f, 1f));
        TestOrders.Move(match, [friend], _east);
        TestOrders.Move(match, SideId.Orange, [enemy], _east);

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.All(new[] { friend, enemy }, unit =>
        {
            Assert.Equal(RoadKind.Paved, TestRoads.At(match, match.GetUnit(unit).Position).Kind);
            Assert.True(match.GetUnit(unit).Position.X - _west.X > 5f * match.GetUnit(unit).Speed, "It is no faster than on open ground.");
        });
    }

    [Fact]
    public void WorkersLayWhatWasPaidAndWhatTheyDontLayIsPaidBack()
    {
        Match match = TestColonies.Begin();
        EntityId[] workers = TestColonies.WorkersOf(match);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        RoadPriceRecord price = match.Mode.Roads!.Paved.Prices.First(price => price.Goods[TestColonies.Stone] > 0);

        Assert.True(TestRoads.Place(match, RoadKind.Paved, new(-14.5f, 0f, 0.5f), new(-9.5f, 0f, 4.5f), workers).Succeeded);
        Assert.Equal(before[TestColonies.Stone] - price.For(10)[TestColonies.Stone], TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone]);
        Assert.True(TestMatches.RunUntil(match, () => TestRoads.LaidOf(match, RoadKind.Paved) >= 4, 30f));
        int laid = TestRoads.LaidOf(match, RoadKind.Paved);
        int inWork = match.Roads!.PlansOf(SideId.Cyan).Count;
        Assert.Equal(10, laid + inWork);
        Assert.True(TestRoads.TearUp(match, new(-14.5f, 0f, 0.5f), new(-9.5f, 0f, 4.5f), workers).Succeeded);
        Assert.Equal(before[TestColonies.Stone] - price.For(laid)[TestColonies.Stone], TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone]);
        Assert.True(TestMatches.RunUntil(match, () => match.Roads.Count == 0 && workers.All(match.IsUnitIdle), 40f));
        Assert.Equal(before[TestColonies.Stone] - price.For(laid)[TestColonies.Stone], TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone]);
    }

    /// <summary>One price is for four cells: who takes them back one at a time gets all of it, and no more.</summary>
    [Fact]
    public void RailBedTakenBackCellByCellIsPaidBackOnce()
    {
        Match match = TestColonies.Begin();
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(TestRoads.Steel, 5), new GoodAmount(TestColonies.Planks, 5)]);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);
        Vector3[] cells = [.. Enumerable.Range(0, 4).Select(cell => new Vector3(0.5f, 0f, -20.5f + cell))];
        Assert.True(TestRoads.Place(match, RoadKind.RailBed, cells[0], cells[3]).Succeeded);
        Assert.NotEqual(before, TestMatches.GoodsOf(match, SideId.Cyan));

        Assert.All(cells, cell => Assert.True(TestRoads.TearUp(match, cell, cell).Succeeded));
        Assert.Equal(before, TestMatches.GoodsOf(match, SideId.Cyan));
    }

    /// <summary>A road takes from the nearest Depot first, and what is taken back lies again where it came from: planning one carries no Goods across the Map.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatWasPaidComesBackToTheDepotItCameFrom(bool depotFalls)
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId far = TestCarts.AddDepot(match, new Vector3(20f, 0f, 0f), TestColonies.Stone, 4);
        int atHq = StoneAt(hq);
        (Vector3 from, Vector3 to) = (new(20.5f, 0f, 4.5f), new(20.5f, 0f, 9.5f));

        Assert.True(TestRoads.Place(match, RoadKind.Paved, from, to).Succeeded);
        Assert.Equal((0, atHq - 2), (StoneAt(far), StoneAt(hq)));
        TestMatches.RunTicks(match, 1); // Through a Keyframe.
        if (depotFalls)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, far));
        }

        Assert.True(TestRoads.TearUp(match, from, to).Succeeded);
        Assert.Equal((depotFalls ? 0 : 4, atHq), (StoneAt(far), StoneAt(hq)));
        Assert.Equal(depotFalls ? (int)(4 * match.Mode.Stores!.CrateShare) : 0, match.Piles.Sum(crate => crate.Amount));
        TestMatches.RunTicks(match, 1);

        int StoneAt(EntityId depot) => TestCarts.HeldAt(match, depot, TestColonies.Stone);
    }

    [Fact]
    public void ARoadIsPaidOnlyFromADepotOneCanWalkFrom()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId far = TestCarts.AddDepot(match, new Vector3(20f, 0f, 0f), TestCarts.Ore, 1);
        for (float z = -32f; z <= 32f; z += 2f)
        {
            match.AddBuilding(SideId.Orange, TestColonies.Sawmill, new Vector3(0f, 0f, z));
        }

        TestMatches.RunTicks(match, 1);
        int atHq = TestCarts.HeldAt(match, hq, TestColonies.Stone);
        (Vector3 from, Vector3 to) = (new(20.5f, 0f, 4.5f), new(20.5f, 0f, 9.5f));

        Assert.Equal(OrderRejection.NoDepotForRoad, TestRoads.Place(match, RoadKind.Paved, from, to).Rejection);

        match.StageGoods(far, StoreRole.Depot, [new GoodAmount(TestColonies.Stone, 6)]);
        Assert.True(TestRoads.Place(match, RoadKind.Paved, from, to).Succeeded);
        Assert.Equal((0, atHq), (TestCarts.HeldAt(match, far, TestColonies.Stone), TestCarts.HeldAt(match, hq, TestColonies.Stone)));
    }

    [Fact]
    public void RailBedStandsInTheWayAllAtOnceUntilARoadCrossesIt()
    {
        Match match = TestRoads.BeginAtOnce();
        int before = match.Pathfinder.NavigationVersion;
        TestRoads.Lay(match, RoadKind.RailBed, new(0.5f, 0f, -20f), new(0.5f, 0f, 20f));
        TestRoads.WaitForRails(match);
        Assert.Equal(before + 1, match.Pathfinder.NavigationVersion);
        Vector3 from = new(-6f, 0f, 5f);
        Vector3 to = new(8f, 0f, 5f);
        Assert.True(LengthOf(match.Pathfinder.FindPath(from, to).Corners) > 30f);

        TestRoads.Lay(match, RoadKind.Dirt, new(-3.5f, 0f, 5.5f), new(4.5f, 0f, 5.5f));
        TestRoads.WaitForRails(match);

        Assert.True(TestRoads.At(match, new(0.5f, 0f, 5.5f)).IsCrossing);
        EntityId walker = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, from);
        TestOrders.Move(match, SideId.Orange, [walker], to);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(walker).Position, to) < 1f, 8f));
    }

    [Fact]
    public void RailBedShutsNoBuildingInAndNoneIsPlacedOnIt()
    {
        Match match = TestRoads.BeginAtOnce();
        Vector3 at = new(5f, 0f, 0f);
        match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, at);
        TestRoads.Lay(match, RoadKind.RailBed, at + new Vector3(-4f, 0f, -4f), at + new Vector3(4f, 0f, 4f));
        // The other half of the ring, but for one cell: then that cell.
        TestRoads.Lay(match, RoadKind.RailBed, at + new Vector3(3f, 0f, 4f), at + new Vector3(-4f, 0f, -2f));
        Assert.Equal(OrderRejection.RailShutsIn, TestRoads.Place(match, RoadKind.RailBed, at + new Vector3(-4f, 0f, -3f), at + new Vector3(-4f, 0f, -3f)).Rejection);

        Assert.Equal(OrderRejection.OnRailBed, TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, at + new Vector3(0f, 0f, 5f)).Rejection);
        TestRoads.Lay(match, RoadKind.Paved, at + new Vector3(8f, 0f, 0f), at + new Vector3(12f, 0f, 0f));
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, at + new Vector3(11f, 0f, 0f)).Succeeded);
        Assert.Equal(RoadKind.None, TestRoads.At(match, at + new Vector3(11f, 0f, 0f)).Kind);
    }

    /// <summary>The ring is allowed, as no building is in it; but whoever stands in it, enemies too, must get out.</summary>
    [Fact]
    public void RailBedRoundAUnitClosesOnlyOnceItHasLeft()
    {
        Match match = TestRoads.BeginAtOnce();
        Vector3 middle = new(8f, 0f, 4f);
        Vector3 outside = new(20f, 0f, 4f);
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, middle);
        TestRoads.Lay(match, RoadKind.RailBed, middle + new Vector3(-4f, 0f, -4f), middle + new Vector3(4f, 0f, 4f));
        TestRoads.Lay(match, RoadKind.RailBed, middle + new Vector3(3f, 0f, 4f), middle + new Vector3(-4f, 0f, -3f));
        TestRoads.WaitForRails(match);
        TestRoads.WaitForRails(match);

        TestOrders.Move(match, SideId.Orange, [enemy], outside);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(enemy).Position, outside) < 1f, 15f));

        TestRoads.WaitForRails(match);
        Assert.False(match.Pathfinder.FindPath(outside, middle).IsComplete);
    }

    [Fact]
    public void ARestoredMatchForgetsTornUpRailBedWhenTheOldOneDoes()
    {
        Match match = TestRoads.BeginAtOnce();
        Vector3 rail = new(-8.5f, 0f, 0.5f);
        TestRoads.Lay(match, RoadKind.RailBed, rail, rail);
        TestRoads.WaitForRails(match);
        Assert.True(TestRoads.TearUp(match, rail, rail, TestColonies.WorkersOf(match)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Roads!.Count == 0, 10f));

        Match restored = ScenarioKeyframes.TwinOf(match);
        TestRoads.WaitForRails(match);
        TestRoads.WaitForRails(restored);

        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }

    [Fact]
    public void ABuildingInTheFogTakesAPlannedRoadAwayOnlyOnceSomebodySeesIt()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        TestMatches.RunTicks(match, 2);
        match.Fog.ExploreAll(SideId.Cyan);
        Vector3 at = new(20f, 0f, 0f);
        EntityId[] workers = TestColonies.WorkersOf(match);
        int stone = TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone];
        Assert.True(TestRoads.Place(match, RoadKind.Paved, at, at, workers).Succeeded);

        match.AddBuilding(SideId.Orange, TestColonies.Sawmill, at);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Single(match.Roads!.PlansOf(SideId.Cyan));

        Assert.True(TestMatches.RunUntil(match, () => match.Roads.PlansOf(SideId.Cyan).Count == 0, 30f));
        Assert.Equal(stone, TestMatches.GoodsOf(match, SideId.Cyan)[TestColonies.Stone]);
    }

    /// <summary>What a chain has to say about a Clanker building is <see cref="Match.LacksRoad"/>.</summary>
    [Fact]
    public void ClankersCarryOnlyWhereARoadLeads()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId[] workers = TestColonies.WorkersOf(match);
        EntityId hq = TestColonies.HqOf(match);
        Vector3 door = match.GetBuilding(hq).Position;
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, door + new Vector3(14f, 0f, 0f)).Created;
        int ore = TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Ore];
        Assert.True(match.LacksRoad(SideId.Cyan, hq, site));
        Assert.Equal(OrderRejection.NoRoad, TestColonies.Carry(match, workers, site).Rejection);

        Assert.True(TestRoads.Place(match, RoadKind.Dirt, door + new Vector3(3.5f, 0f, 0.5f), door + new Vector3(11.5f, 0f, 0.5f)).Succeeded);

        Assert.True(match.Roads!.Count > 0 && TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Ore] < ore);
        Assert.False(match.LacksRoad(SideId.Cyan, hq, site));
        Assert.True(TestColonies.Carry(match, workers, site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, site, StoreRole.Site) == match.Definitions.GetBuilding(TestColonies.Depot).Cost, 60f));
    }

    [Fact]
    public void TheWayForARoadLeadsRoundAnEventGround()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        BuildingState hq = match.GetBuilding(TestColonies.HqOf(match));
        match.AddEventGround(hq.Position + new Vector3(12f, 0f, 0f), 12);
        BuildingState site = match.GetBuilding(TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, hq.Position + new Vector3(24f, 0f, 0f)).Created);

        IReadOnlyList<(int X, int Z)> way = match.RoadWayBetween(SideId.Cyan, hq, site);
        for (int i = 1; i < way.Count; i++)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceRoad(SideId.Cyan, RoadKind.Dirt, way[i - 1], way[i]));
        }

        Assert.False(match.LacksRoad(SideId.Cyan, hq.Id, site.Id));
    }

    [Fact]
    public void HaulersOfClankersLeaveABuildingAloneUntilARoadLeadsThere()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, haulers: 2);
        Vector3 door = match.GetBuilding(TestColonies.HqOf(match)).Position;
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Sawmill, door + new Vector3(11f, 0f, 0f)).Created;
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Empty(match.Stores!.Hauls);
        Assert.Equal(HaulingState.NoRoad, match.HaulingAt(match.GetBuilding(site))!.Value.State);

        Assert.True(TestRoads.Place(match, RoadKind.Dirt, door + new Vector3(3.5f, 0f, 0.5f), door + new Vector3(8.5f, 0f, 0.5f)).Succeeded);

        Assert.Equal(HaulingState.Served, match.HaulingAt(match.GetBuilding(site))!.Value.State);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, site, StoreRole.Site) == match.Definitions.GetBuilding(TestColonies.Sawmill).Cost, 60f));
    }

    [Fact]
    public void AGuestSeesTheRoadsItsTeamHasSeen()
    {
        Match match = TestRoads.BeginAtOnce(fogOfWar: true);
        TestMatches.RunTicks(match, 2); // The fog lifts.
        TestRoads.Lay(match, RoadKind.Dirt, new(-14.5f, 0f, 0.5f), new(-9.5f, 0f, 3.5f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        MatchView rival = Observer.Observe(match, Viewer.Of(SideId.Orange));

        Assert.True(match.Roads!.Codes.SequenceEqual(own.Roads!.Codes));
        Assert.Equal(-1, rival.Roads!.Codes.IndexOfAnyExcept((byte)0));
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, own);
        Assert.Equal(own.Roads, MatchViewCodec.Read(new PacketReader(writer.ToArray())).Roads);
    }

    /// <summary>What Carts will drive on (#171): the long way over Rail-bed, and straight on over the crossing.</summary>
    [Fact]
    public void ACartTakesTheQuickestRoadsAndGoesStraightOverACrossing()
    {
        Match match = TestRoads.BeginAtOnce();
        RoadNetwork roads = match.Roads!;
        TestRoads.Lay(match, RoadKind.Dirt, new(-10.5f, 0f, 0.5f), new(10.5f, 0f, 0.5f));
        TestRoads.Lay(match, RoadKind.RailBed, new(-10.5f, 0f, 1.5f), new(-10.5f, 0f, 5.5f));
        TestRoads.Lay(match, RoadKind.RailBed, new(-10.5f, 0f, 5.5f), new(10.5f, 0f, 1.5f));
        TestRoads.Lay(match, RoadKind.Dirt, new(0.5f, 0f, 3.5f), new(0.5f, 0f, 8.5f));
        List<int> route = [];

        Assert.True(roads.TryFindRoute([Cell(-10.5f, 0.5f)], [Cell(10.5f, 0.5f)], route));
        Assert.Contains(Cell(0.5f, 5.5f), route);
        Assert.True(roads.IsJunction(Cell(0.5f, 5.5f)));
        Assert.False(roads.TryFindRoute([Cell(-10.5f, 0.5f)], [Cell(0.5f, 8.5f)], route)); // It can't turn off the rails there.
        int version = roads.Version;
        TestRoads.Lay(match, RoadKind.Dirt, new(0.5f, 0f, 1.5f), new(0.5f, 0f, 2.5f));
        Assert.True(roads.Version > version && roads.TryFindRoute([Cell(-10.5f, 0.5f)], [Cell(0.5f, 8.5f)], route));

        int Cell(float x, float z)
        {
            (int cellX, int cellZ) = TestRoads.CellOf(match, new Vector3(x, 0f, z));
            return roads.IndexOf(cellX, cellZ);
        }
    }

    [Fact]
    public void RoadsLeadUpRampsButNotUpCliffs()
    {
        MapTerrain terrain = TestElevationMaps.TwoLevelMap().Terrain;
        BuildGrid grid = new(terrain.CellsX, terrain.CellsZ, terrain.Origin);
        byte[] codes = [.. Enumerable.Repeat(RoadCell.Of(RoadKind.Dirt).Code, grid.CellsX * grid.CellsZ)];
        RoadCells cells = new(grid, terrain);
        MapRamp ramp = terrain.Ramps[0];

        Assert.All(Enumerable.Range(ramp.MinX - 1, ramp.SizeX + 1), x => Assert.True(Leads(x, ramp.MinZ + 1, RoadSides.East)));
        Assert.False(Leads(31, ramp.MinZ - 5, RoadSides.East));
        Assert.False(Leads(30, ramp.MinZ - 1, RoadSides.South));

        bool Leads(int x, int z, RoadSides side) => (RoadLinks.Of(codes, cells, (z * grid.CellsX) + x) & side) != 0;
    }

    /// <summary>A LAN Guest has only its view to go by, and the player only the preview.</summary>
    [Fact]
    public void ThePreviewSaysWhatTheOrderWillDo()
    {
        Match match = TestRoads.BeginAtOnce(fogOfWar: true);
        TestMatches.RunTicks(match, 2);
        TestRoads.Lay(match, RoadKind.RailBed, new(-13.5f, 0f, -4.5f), new(-13.5f, 0f, 4.5f));
        TestMatches.RunTicks(match, 2);
        Vector3 from = new(-24.5f, 0f, 0.5f); // In the HQ, over the rails and out into the fog.
        Vector3 to = new(20.5f, 0f, 3.5f);
        List<int> line = RoadGround.CellsBetween(match.BuildGrid, TestRoads.CellOf(match, from), TestRoads.CellOf(match, to), xFirst: true);
        GoodAmounts before = TestMatches.GoodsOf(match, SideId.Cyan);

        RoadOffer offer = RoadPreview.Of(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, match.Roads!.Cells, SideId.Cyan, RoadKind.Paved, line);
        Assert.Equal(OrderRejection.None, offer.Refusal);
        TestRoads.Lay(match, RoadKind.Paved, from, to);

        Assert.All(offer.Cells, cell => Assert.Equal(cell.Becomes, match.Roads.At(cell.Cell)));
        Assert.Equal([RoadAnswer.Free, RoadAnswer.Blocked, RoadAnswer.Unknown], offer.Cells.Select(cell => cell.Answer).Distinct().Order());
        Assert.All(before, had => Assert.Equal(had.Amount - offer.Cost[had.Good], TestMatches.GoodsOf(match, SideId.Cyan)[had.Good]));
    }

    private static float LengthOf(IReadOnlyList<Vector3> way) => way.Zip(way.Skip(1), Vector3.Distance).Sum();
}
