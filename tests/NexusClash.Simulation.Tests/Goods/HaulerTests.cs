using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>Workers who haul for an HQ or a Depot by themselves. The conservation check of <see cref="ScenarioKeyframes"/> runs after every tick here too.</summary>
public sealed class HaulerTests
{
    /// <summary>The player places a Sawmill, has two Workers build it and sends them in: the rest happens by itself.</summary>
    [Fact]
    public void TheFirstSawmillRunsWithoutACarryOrder()
    {
        Match match = TestColonies.Begin(haulers: null);
        EntityId[] workers = TestColonies.WorkersOf(match);
        int planks = PlanksAtHq(match);
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Sawmill, HqAt(match) + new Vector3(9f, 0f, 0f)).Created;

        TestOrders.For(match, MatchOrderKind.Build, workers[..2], site);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 90f));
        int spent = planks - PlanksAtHq(match);
        TestOrders.For(match, MatchOrderKind.Crew, workers[..2], site);

        Assert.True(TestMatches.RunUntil(match, () => PlanksAtHq(match) > planks - spent, 60f));
    }

    [Fact]
    public void TwoHaulersNeverFetchTheSameGoodsAndOneThatIsGoneFreesThem()
    {
        Match match = TestColonies.Begin(haulers: 3);
        EntityId mill = Mill(match, new Vector3(9f, 0f, 0f), outTray: 4);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count > 0, 2f));
        EntityId first = Assert.Single(match.Stores!.Hauls).Carrier;
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Single(match.Stores.Hauls);
        Assert.Equal(3, match.Stores.HaulersOf(TestColonies.HqOf(match)).Count);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [first], HqAt(match) + new Vector3(-9f, 0f, 9f), 0f, 0.4f));
        Assert.Empty(match.Stores.Hauls);
        TestMatches.RunUntil(match, () => match.Stores.Hauls.Count > 0, 2f);
        EntityId second = Assert.Single(match.Stores.Hauls).Carrier;
        Assert.NotEqual(first, second);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, second));
        Assert.Empty(match.Stores.Hauls);

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, mill, StoreRole.OutTray).Total == 0, 30f)); // The Mill has no crew, so it makes no more.
    }

    [Fact]
    public void FirstCallComesBeforeTheEmptiestTrayAndThatBeforeTheFullest()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId emptiest = Mill(match, new Vector3(9f, 0f, 0f), outTray: 1, inTray: 2);
        EntityId favoured = Mill(match, new Vector3(0f, 0f, 9f), outTray: 8, inTray: 6);
        EntityId fullest = Mill(match, new Vector3(0f, 0f, -9f), outTray: 16);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetFirstCall(SideId.Cyan, favoured, true));

        List<EntityId> served = [];
        EntityId last = default;
        TestMatches.RunUntil(match, () =>
        {
            if (match.Stores!.Hauls.FirstOrDefault() is { Carrier.IsNone: false, IsPickedUp: false } haul && (haul.From, haul.To) is var trip
                && (haul.From == TestColonies.HqOf(match) ? haul.To : haul.From) is EntityId place && place != last)
            {
                served.Add(place);
                last = place;
            }

            return served.Count == 3;
        }, 120f);

        Assert.Equal([favoured, emptiest, fullest], served);
        Assert.Equal(OrderRejection.AlreadySet, TestMatches.Order(match, SideId.Cyan, MatchOrder.SetFirstCall(SideId.Cyan, favoured, true)).Rejection);
    }

    /// <summary>With more full trays than hands the farthest would never be cleared, and people would starve beside their food.</summary>
    [Fact]
    public void WhatPeopleLiveByIsFetchedFirstWhileTheHqHasLittleOfIt()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId hq = TestColonies.HqOf(match);
        TestColonies.Empty(match, hq, TestMoods.Rations);
        Mill(match, new Vector3(9f, 0f, 0f), outTray: 16);
        EntityId kitchen = match.AddBuilding(SideId.Cyan, new DefinitionId("cookhouse"), HqAt(match) + new Vector3(0f, 0f, 11f));
        match.StageGoods(kitchen, StoreRole.OutTray, [new GoodAmount(TestMoods.Rations, 2)]);

        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count > 0, 2f));
        Assert.Equal(TestMoods.Rations, Assert.Single(match.Stores!.Hauls).Good);
    }

    [Fact]
    public void WhereCirclesOverlapTheNearestDepotServesAndOutsideAllNobodyDoes()
    {
        Match match = TestColonies.Begin(haulers: 0);
        EntityId hq = TestColonies.HqOf(match);
        float reach = match.Mode.Stores!.DepotReach;
        EntityId shared = Mill(match, new Vector3(10f, 0f, 0f), outTray: 4);
        EntityId outside = Mill(match, new Vector3(16f, 0f, reach + 1f), outTray: 4);
        EntityId inside = Mill(match, new Vector3(16f, 0f, -reach + 1f), outTray: 4);
        DepotForecast before = new(Observer.Observe(match, Viewer.Of(SideId.Cyan)), SideId.Cyan, reach, match.Definitions.SharesWithin);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, HqAt(match) + new Vector3(16f, 0f, 0f));

        // The preview showed what the match then does.
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        Assert.Equal([shared, inside], before.ServedFrom(match.GetBuilding(depot).Position).Select(each => each.Id));
        Assert.Equal([shared, inside], new DepotForecast(view, SideId.Cyan, reach, match.Definitions.SharesWithin).ServedBy(depot).Select(each => each.Id));
        Assert.Equal(new EntityId[] { depot, default, depot }, new[] { shared, outside, inside }.Select(mill => view.Buildings.Single(each => each.Id == mill).Detail!.Hauling!.Depot));

        TestColonies.WorkerBeside(match, depot, new Vector3(4f, 0f, 0f));
        TestMatches.RunTicks(match, 40 * TickRate.TicksPerSecond);
        Assert.Equal([0, 4, 0], new[] { shared, outside, inside }.Select(mill => TestColonies.In(match, mill, StoreRole.OutTray).Total));
        Assert.Equal(8, TestColonies.In(match, depot, StoreRole.Depot)[TestColonies.Planks]);
        Assert.Empty(match.Stores!.HaulersOf(hq));
    }

    [Fact]
    public void WithFewerHaulersTheOneWithALoadBringsItInFirst()
    {
        Match match = TestColonies.Begin(haulers: 2);
        EntityId hq = TestColonies.HqOf(match);
        Mill(match, new Vector3(9f, 0f, 0f), outTray: 4);
        int planks = PlanksAtHq(match);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Any(haul => haul.IsPickedUp), 30f));
        EntityId carrier = match.Stores!.Hauls.Single().Carrier;

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetHaulers(SideId.Cyan, hq, 0)).Succeeded);
        Assert.Equal([carrier], match.Stores.HaulersOf(hq));
        TestMatches.RunUntil(match, () => match.IsUnitIdle(carrier), 30f);

        Assert.Empty(match.Stores.HaulersOf(hq));
        Assert.Equal(planks + 4, PlanksAtHq(match));
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, SideId.Cyan, MatchOrder.SetHaulers(SideId.Cyan, hq, match.Mode.Stores!.MaxHaulers + 1)).Rejection);
    }

    [Fact]
    public void ABuildingNobodyCanReachIsLeftAloneUntilThereIsAWay()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId hq = TestColonies.HqOf(match);
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(ShippedGoods.Wood, 20)]);
        EntityId shut = Mill(match, new Vector3(0f, 0f, 10f), outTray: 0, inTray: 0);
        EntityId open = Mill(match, new Vector3(0f, 0f, -9f), outTray: 8);
        List<EntityId> wall = WallAround(match, match.GetBuilding(shut).Position);

        Assert.True(TestMatches.RunUntil(match, () => match.HaulingAt(match.GetBuilding(shut))!.Value.State == HaulingState.NoWayThere, 20f));
        TestMatches.RunTicks(match, 1);
        Assert.DoesNotContain(match.Stores!.Hauls, haul => haul.To == shut);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, open, StoreRole.OutTray).Total == 0, 60f));
        Assert.Equal(0, TestColonies.In(match, shut, StoreRole.InTray).Total);

        foreach (EntityId piece in wall)
        {
            TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, piece));
        }

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, shut, StoreRole.InTray).Total > 0, 40f));
    }

    [Fact]
    public void AHaulerThatIsShutInGivesItsPlaceToAnotherAndCostsNoBuildingItsHaulers()
    {
        Match match = TestColonies.Begin(haulers: 0);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(10f, 0f, 0f));
        match.Stores!.At(depot)!.Haulers = 1;
        EntityId shutIn = TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, 9f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsHauler(shutIn), 2f));
        WallAround(match, match.GetUnit(shutIn).Position);
        EntityId other = TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, -9f));
        EntityId mill = Mill(match, new Vector3(39f, 0f, 0f), outTray: 4);

        Assert.True(TestMatches.RunUntil(match, () => match.IsHauler(other), 10f));
        Assert.False(match.IsHauler(shutIn));
        Assert.Equal(HaulingState.Served, match.HaulingAt(match.GetBuilding(mill))!.Value.State);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, mill, StoreRole.OutTray).Total == 0, 30f));
    }

    [Fact]
    public void ANeutralBuildingIsSeenAndDestroyedWithoutFirstCall()
    {
        Match match = TestColonies.Begin();
        EntityId ruin = match.AddBuilding(SideId.Neutral, TestColonies.Sawmill, Vector3.Zero);

        Assert.False(Observer.Observe(match, Viewer.Spectator).Buildings.Single(each => each.Id == ruin).Detail!.HasFirstCall);
        DefinitionId fighter = match.Definitions.Units.First(unit => unit.IsCombatUnit).Id;
        EntityId[] fighters = [.. Enumerable.Range(0, 6).Select(i => match.SpawnUnit(SideId.Orange, fighter, new Vector3(5f, 0f, i - 3f)))];
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, fighters, ruin).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.All(each => each.Id != ruin), 90f));
    }

    /// <summary>A closed ring of the rival's Depots round <paramref name="middle"/>, with some metres of ground inside.</summary>
    private static List<EntityId> WallAround(Match match, Vector3 middle)
    {
        List<EntityId> wall = [];
        for (int x = -2; x <= 2; x++)
        {
            for (int z = -2; z <= 2; z++)
            {
                if (System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)) == 2)
                {
                    wall.Add(match.AddBuilding(SideId.Orange, TestColonies.Depot, middle + new Vector3(x * 2f, 0f, z * 2f)));
                }
            }
        }

        return wall;
    }

    private static Vector3 HqAt(Match match) => match.GetBuilding(TestColonies.HqOf(match)).Position;

    private static int PlanksAtHq(Match match) => TestColonies.In(match, TestColonies.HqOf(match), StoreRole.Depot)[TestColonies.Planks];

    /// <summary>A Sawmill without a crew, so that only haulers change what lies in it. Its In-tray is full unless <paramref name="inTray"/> says how much there is.</summary>
    private static EntityId Mill(Match match, Vector3 fromHq, int outTray, int? inTray = null)
    {
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, HqAt(match) + fromHq);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, inTray ?? match.Stores!.LimitsOf(match.Stores.At(mill)!.InTray!)[ShippedGoods.Wood])]);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, outTray)]);
        return mill;
    }
}
