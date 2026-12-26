using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Stealing;

/// <summary>
/// Raids and crates where Goods lie in stores: Orange robs Cyan. The conservation check of <see cref="ScenarioKeyframes"/> runs after every
/// tick here too, so each of these tests also proves that no Goods come or go unnoticed.
/// </summary>
public sealed class RaidTests
{
    [Fact]
    public void ARaiderBringsAnArmfulToItsNearestDepotAndIsSlowerWithIt()
    {
        Match match = TestColonies.Begin();
        EntityId mill = Mill(match, planks: 10);
        EntityId hq = OrangeHq(match);
        EntityId depot = match.AddBuilding(SideId.Orange, TestColonies.Depot, new Vector3(12f, 0f, 0f));
        int planks = PlanksIn(match, hq);
        EntityId raider = Raider(match, new Vector3(-4f, 0f, 0f));

        List<TickEvent> events = [];
        Assert.Equal(OrderRejection.None, Raid(match, raider, mill));
        while (match.GetUnit(raider).Stolen == null)
        {
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        Assert.Equal((mill, SideId.Cyan), Assert.Single(events.OfType<RobberyStarted>()) is var alert ? (alert.Target, alert.Side) : default);
        Assert.Equal(new GoodAmount(TestColonies.Planks, 4), Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(unit => unit.Id == raider).Load);

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Vector3 from = match.GetUnit(raider).Position;
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.True(UnitMover.FlatDistance(from, match.GetUnit(raider).Position) < 0.9f * match.GetUnit(raider).Speed);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(raider), 40f));
        Assert.Equal((4, 0, 6), (PlanksIn(match, depot), PlanksIn(match, hq) - planks, PlanksIn(match, mill, StoreRole.OutTray)));
    }

    /// <summary>A Hero whose hits steal takes only what lies where he hits, and it falls at his feet: neither leaves another Depot nor comes to one.</summary>
    [Fact]
    public void AHeroWhoStealsWithHitsMovesNoGoodsAcrossTheMap()
    {
        Match match = TestColonies.Begin(ShippedBlackquill.Id);
        EntityId hq = OrangeHq(match);
        EntityId mill = Mill(match, planks: 3);
        int atHq = match.Stores!.HeldIn(match.Stores.At(TestColonies.HqOf(match))!.Depot!).Total;
        int atHome = match.Stores.HeldIn(match.Stores.At(hq)!.Depot!).Total;
        EntityId jackdaw = match.SpawnUnit(SideId.Orange, ShippedHeroes.JackdawFinch, match.GetBuilding(mill).Position + new Vector3(3f, 0f, 0f));
        TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [jackdaw], mill));

        Assert.True(TestMatches.RunUntil(match, () => match.Piles.Sum(crate => crate.Amount) == 4, 30f));
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.Equal((0, 4), (PlanksIn(match, mill, StoreRole.OutTray), match.Piles.Sum(crate => crate.Amount)));
        Assert.Equal((atHq, atHome), (match.Stores.HeldIn(match.Stores.At(TestColonies.HqOf(match))!.Depot!).Total, match.Stores.HeldIn(match.Stores.At(hq)!.Depot!).Total));
    }

    [Fact]
    public void ALoadedRaiderGoesWhereItIsToldInstead()
    {
        Match match = TestColonies.Begin();
        EntityId mill = Mill(match, planks: 10);
        EntityId hq = OrangeHq(match);
        EntityId depot = match.AddBuilding(SideId.Orange, TestColonies.Depot, new Vector3(12f, 0f, 0f));
        int planks = PlanksIn(match, hq);
        EntityId raider = Raider(match, new Vector3(-4f, 0f, 0f));
        Raid(match, raider, mill);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 20f));

        TestOrders.Move(match, SideId.Orange, [raider], new Vector3(0f, 0f, 8f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(raider), 20f));
        Assert.NotNull(match.GetUnit(raider).Stolen);
        Assert.Equal(OrderRejection.None, TestOrders.Submit(match, MatchOrderKind.DeliverCargo, SideId.Orange, [raider], hq).Rejection);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(raider), 60f));
        Assert.Equal((0, 4), (PlanksIn(match, depot), PlanksIn(match, hq) - planks));
    }

    /// <summary>One that is attacked while it robs strikes back where it stands. It neither leaves its raid for that nor goes after anybody.</summary>
    [Fact]
    public void ARaiderFightsBackWhileItRobs()
    {
        Match match = TestColonies.Begin(changes: "modes.long_combined.Stores.RaidSeconds=20");
        EntityId mill = Mill(match, planks: 10);
        EntityId raider = Raider(match, new Vector3(-4f, 0f, 0f));
        Raid(match, raider, mill);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stealing!.Phase == StealingPhase.Robbing, 20f));
        EntityId guard = match.SpawnUnit(SideId.Cyan, match.GetUnit(raider).Definition, match.GetUnit(raider).Position + new Vector3(1f, 0f, 0f));
        TestOrders.For(match, MatchOrderKind.Attack, [guard], raider);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(guard).IsDamaged, 5f));
        Assert.True(match.GetUnit(raider).IsDamaged);
        Assert.Equal(StealingPhase.Robbing, match.GetUnit(raider).Stealing!.Phase);
    }

    /// <summary>What a raider dies with lies there. The owner's haulers bring it in without an Order when it lies in their circle, and elsewhere it is gone after a while.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADeadRaidersLoadIsBroughtInOrExpires(bool haulersNear)
    {
        Match match = TestColonies.Begin(haulers: haulersNear ? 1 : 0, changes: ["modes.long_combined.Stores.CrateSeconds=60"]);
        EntityId mill = Mill(match, planks: 4);
        EntityId raider = Raider(match, new Vector3(-12f, 0f, 5f));
        match.Stores!.At(TestColonies.HqOf(match))!.Haulers = 0;
        Raid(match, raider, mill);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 20f));
        match.Stores.At(TestColonies.HqOf(match))!.Haulers = haulersNear ? 1 : 0;
        int planks = PlanksIn(match, TestColonies.HqOf(match));

        TestMatches.Order(match, SideId.Orange, MatchOrder.DebugDestroy(SideId.Orange, raider));
        Assert.Equal((TestColonies.Planks, 4), Assert.Single(match.Piles) is var crate ? (crate.Good, crate.Amount) : default);
        TestMatches.RunTicks(match, 61 * TickRate.TicksPerSecond);

        Assert.Empty(match.Piles);
        Assert.Equal(haulersNear ? 4 : 0, PlanksIn(match, TestColonies.HqOf(match)) - planks);
        Assert.Equal(haulersNear ? 0 : 4, match.Stores.Ledger[GoodsFlow.LostOnGround, match.Stores.IndexOf(TestColonies.Planks)]);
    }

    /// <summary>In one tick the hauler that was sent for a crate comes before everybody with an Order for it, and among those the lowest entity id is first.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoTakesTheSameCrateInOneTickIsSettled(bool haulerToo)
    {
        Match match = TestColonies.Begin(haulers: 0);
        EntityId hq = TestColonies.HqOf(match);
        SendWorkersAway(match);
        Vector3 at = match.GetBuilding(hq).Position + new Vector3(0f, 0f, -8f);
        EntityId raider = Raider(match, at + new Vector3(0.6f, 0f, 0f));
        EntityId second = Raider(match, at + new Vector3(0f, 0f, -0.6f));
        EntityId hauler = TestColonies.WorkerBeside(match, hq, new Vector3(-0.6f, 0f, -8f));
        EntityId crate = match.AddPile(TestColonies.Planks, at, 4, 60f);
        if (haulerToo)
        {
            // It has the crate in hand when the raiders come, so all three are due in one tick.
            match.Stores!.At(hq)!.Haulers = 1;
            Assert.True(TestMatches.RunUntil(match, () => match.Stores.Hauls.Any(haul => haul.IsFromGround && haul.Carrier == hauler), 2f));
            while (match.GetUnit(hauler).Gathering!.UnloadTimer + (1.5f * TickRate.TickSeconds) < match.Definitions.GetUnit(match.GetUnit(hauler).Definition).Gathering!.UnloadSeconds)
            {
                TestMatches.RunTicks(match, 1);
            }

            Assert.Equal(4, match.Piles.Single().Amount);
        }

        Assert.Equal(2, TestOrders.Submit(match, MatchOrderKind.GatherPile, SideId.Orange, [second, raider], crate).Accepted);
        Assert.True(TestMatches.RunUntil(match, () => match.Piles.Count == 0, 2f));

        Assert.Equal(haulerToo, match.GetUnit(hauler).Gathering!.HasCargo);
        Assert.Equal(!haulerToo, match.GetUnit(raider).Stolen != null);
        Assert.Null(match.GetUnit(second).Stolen);
    }

    /// <summary>A crate nobody gets to, here under the HQ, keeps no hauler from the one behind it or from its other work. Haulers don't search for a way to it at every look.</summary>
    [Fact]
    public void ACrateOutOfReachHoldsNobodyUp()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId hq = TestColonies.HqOf(match);
        Vector3 at = match.GetBuilding(hq).Position;
        EntityId buried = match.AddPile(TestColonies.Planks, at, 4, 60f);
        EntityId other = match.AddPile(TestColonies.Planks, at + new Vector3(0f, 0f, -9f), 4, 60f);

        Assert.True(TestMatches.RunUntil(match, () => match.Piles.All(pile => pile.Id != other), 15f));
        Assert.Equal(buried, Assert.Single(match.Piles).Id);
        Assert.True(match.Stores!.At(hq)!.IsOutOfReach(buried, match.Tick));
    }

    /// <summary>A raider leaves the waste of a Depot alone, however much of it there is, and takes it only off a heap, where nothing else lies.</summary>
    [Fact]
    public void WasteIsTakenOnlyWhereThereIsNothingBetter()
    {
        Match match = TestColonies.Begin();
        DefinitionId slag = new("slag");
        EntityId depot = TestCarts.AddDepot(match, Vector3.Zero, TestColonies.Planks, 4);
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(slag, 30)]);
        EntityId heap = match.AddBuilding(SideId.Cyan, new DefinitionId("waste_heap"), new Vector3(0f, 0f, 12f));
        match.StageGoods(heap, StoreRole.Heap, [new GoodAmount(slag, 20)]);
        EntityId first = Raider(match, new Vector3(5f, 0f, 0f));
        EntityId second = Raider(match, new Vector3(3f, 0f, 12f));

        Assert.Equal(OrderRejection.None, Raid(match, first, depot));
        Assert.Equal(OrderRejection.None, Raid(match, second, heap));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(first).Stolen != null && match.GetUnit(second).Stolen != null, 20f));

        Assert.Equal((TestColonies.Planks, slag), (match.GetUnit(first).Stolen!.Value.Good, match.GetUnit(second).Stolen!.Value.Good));
    }

    /// <summary>What lies in a tray for a hauler can be gone when it gets there.</summary>
    [Fact]
    public void ARaiderTakesWhatAHaulerWasPromised()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("stone_station"), new Vector3(-11f, 0f, 0f));
        match.StageGoods(station, StoreRole.OutTray, [new GoodAmount(TestColonies.Stone, 4)]);
        EntityId raider = Raider(match, match.GetBuilding(station).Position + new Vector3(3f, 0f, 0f));
        SendWorkersAway(match);
        TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(-8f, 0f, 8f));
        Raid(match, raider, station);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count > 0, 2f));
        match.GetUnit(raider).Stealing!.Seconds = 10f;

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 10f));
        Assert.Empty(match.Stores!.Hauls);
    }

    /// <summary>A building out of sight may be gone: nobody hears that from the Order, only from going there.</summary>
    [Fact]
    public void ARaidOnARememberedBuildingTellsNothingUntilTheRaiderIsThere()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId mill = Mill(match, planks: 4);
        EntityId raider = Raider(match, match.GetBuilding(mill).Position + new Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 2);
        TestOrders.Move(match, SideId.Orange, [raider], new Vector3(26f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(raider), 30f));
        Assert.Equal(OrderRejection.TargetNotVisible, Raid(match, raider, new EntityId(99999)));
        Assert.Equal(OrderRejection.None, Raid(match, raider, mill));
        (UnitActivity?, RoutePoint?) shown = Shown();
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, mill));
        Assert.DoesNotContain(match.Buildings, building => building.Id == mill);
        Assert.Equal((UnitActivityKind.MovingToSteal, TestColonies.Sawmill), (shown.Item1!.Value.Kind, shown.Item1.Value.Subject));
        Assert.Equal(shown, Shown());

        Assert.Equal(OrderRejection.None, Raid(match, raider, mill));
        Assert.Equal(shown, Shown());
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(raider), 40f));
        Assert.True(match.GetUnit(raider).Position.X < 0f);
        Assert.Null(match.GetUnit(raider).Stolen);

        // What its own player sees of its Order.
        (UnitActivity?, RoutePoint?) Shown()
        {
            UnitDetail detail = Observer.Observe(match, Viewer.Of(SideId.Orange)).Units.Single(unit => unit.Id == raider).Detail!;
            return (detail.Activity, detail.Route!.Current);
        }
    }

    /// <summary>Whoever loses the building sees who is at it only when it sees them; another Team hears nothing.</summary>
    [Fact]
    public void OnlyTheVictimsTeamIsWarned()
    {
        TickEvent[] warning = [new RobberyStarted(1, SideId.Cyan, Vector3.Zero, new EntityId(3))];
        Match match = TestColonies.Begin(fogOfWar: true);

        Assert.Single(Observer.FilterEvents(warning, null, Observer.Observe(match, Viewer.Of(SideId.Cyan))));
        Assert.Empty(Observer.FilterEvents(warning, null, Observer.Observe(match, Viewer.Of(SideId.Orange))));
    }

    [Fact]
    public void ACartStandsWhileItIsRobbedAndGoesOnWithTheRest()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => state.Load != null && state.Position.X > 0f, 60f), TestCarts.Describe(state));
        EntityId raider = Raider(match, state.Position + new Vector3(5f, 0f, 3f));
        Assert.Equal(OrderRejection.None, Raid(match, raider, cart));
        int loaded = state.Amount;

        Assert.True(TestMatches.RunUntil(match, () => state.IsHeldUp, 10f), TestCarts.Describe(state));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 10f), TestCarts.Describe(state));
        int left = loaded - match.Definitions.GetUnit(match.GetUnit(raider).Definition).Stealing!.Amount;
        Assert.InRange(left, 1, loaded - 1);
        Assert.Equal(loaded - left, match.GetUnit(raider).Stolen!.Value.Amount);
        Assert.Equal(left, state.Amount);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) == left, 90f), TestCarts.Describe(state));
    }

    /// <summary>A destroyed building leaves a part of what it held, one taken down all of it, and beside it what comes back of its price.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatABuildingHeldLiesWhereItStood(bool destroyed)
    {
        Match match = TestColonies.Begin();
        EntityId depot = TestCarts.AddDepot(match, Vector3.Zero, TestColonies.Planks, 40);
        TestMatches.RunTicks(match, 1);
        if (destroyed)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, depot));
        }
        else
        {
            Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, depot).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => match.Buildings.All(building => building.Id != depot), 60f));
        }

        int left = match.Piles.Where(pile => pile.Good == TestColonies.Planks).Sum(pile => pile.Amount);
        int back = destroyed ? 0 : (int)(match.Definitions.GetBuilding(TestColonies.Depot).Cost[TestColonies.Planks] * match.Definitions.Rules.DeconstructRefundFraction);
        Assert.Equal(40 + back - left, match.Stores!.Ledger[GoodsFlow.LostWithBuilding, match.Stores.IndexOf(TestColonies.Planks)]);
        Assert.True(destroyed ? left is > 0 and < 40 : left == 40 + back, $"{left} planks are left.");
    }

    /// <summary>The Blackquill's own thieves take more, at full speed, and go back for more by themselves.</summary>
    [Fact]
    public void APilfererGoesBackForMore()
    {
        Match match = TestColonies.Begin(ShippedBlackquill.Id);
        EntityId depot = TestCarts.AddDepot(match, Vector3.Zero, TestColonies.Planks, 40);
        EntityId hq = OrangeHq(match);
        DefinitionId pilferer = match.Definitions.Units.First(unit => unit.Stealing is { GoesBack: true }).Id;
        EntityId thief = match.SpawnUnit(SideId.Orange, pilferer, new Vector3(4f, 0f, 0f));
        int planks = PlanksIn(match, hq);
        int load = match.Definitions.GetUnit(pilferer).Stealing!.Amount;

        Assert.Equal(OrderRejection.None, Raid(match, thief, depot));
        Assert.True(TestMatches.RunUntil(match, () => PlanksIn(match, hq) == planks + (2 * load), 90f));
        Assert.Equal(40 - (2 * load), PlanksIn(match, depot));
    }

    /// <summary>With a building its trays change hands too: the new owner can use what lies there, and the old one's haulers let go of it.</summary>
    [Fact]
    public void ABuildingThatChangesHandsTakesItsStoresAlong()
    {
        Match match = TestColonies.Begin(haulers: 1);
        EntityId mill = Mill(match, planks: 4);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count > 0, 2f));
        int before = match.Goods.Available(SideId.Orange, GoodsContext.SideWide)[TestColonies.Planks];

        match.ChangeOwner(match.GetBuilding(mill), SideId.Orange);
        TestMatches.RunTicks(match, 1);

        Assert.Empty(match.Stores!.Hauls);
        Assert.Equal(SideId.Orange, match.Stores.At(mill)!.Side);
        Assert.Equal(before + 4, match.Goods.Available(SideId.Orange, GoodsContext.SideWide)[TestColonies.Planks]);
    }

    private static OrderRejection Raid(Match match, EntityId raider, EntityId target) =>
        TestOrders.Submit(match, MatchOrderKind.Steal, SideId.Orange, [raider], target).Rejection;

    private static EntityId Raider(Match match, Vector3 at) => match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Stealing is { GoesBack: false }).Id, at);

    private static EntityId OrangeHq(Match match) => match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(24f, 0f, 0f));

    private static EntityId Mill(Match match, int planks)
    {
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-11f, 0f, 0f));
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 1)]);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, planks)]);
        return mill;
    }

    private static int PlanksIn(Match match, EntityId building, StoreRole role = StoreRole.Depot) => TestColonies.In(match, building, role)[TestColonies.Planks];

    private static void SendWorkersAway(Match match)
    {
        foreach (EntityId worker in TestColonies.WorkersOf(match))
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, worker));
        }
    }
}
