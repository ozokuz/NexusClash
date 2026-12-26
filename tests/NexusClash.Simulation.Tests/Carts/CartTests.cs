using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Carts;

/// <summary>Carts that a player puts on a line between two Depots, and what becomes of them and their Goods. The conservation check of <see cref="ScenarioKeyframes"/> runs after every tick here too.</summary>
public sealed class CartTests
{
    [Fact]
    public void ALineBringsWhatADepotDoesNotKeepAndTakesSomethingBack()
    {
        (Match match, EntityId west, EntityId east, _) = TestCarts.TwoDepots();
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetKeep(SideId.Cyan, west, TestCarts.Wood, 50));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetKeep(SideId.Cyan, east, TestCarts.Ore, 90));
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood, back: TestCarts.Ore);

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) == 50, 240f), TestCarts.Describe(TestCarts.CartsOf(match).First()));

        Assert.Equal(50, TestCarts.HeldAt(match, west, TestCarts.Wood));
        Assert.Equal((90, 10), (TestCarts.HeldAt(match, east, TestCarts.Ore), TestCarts.HeldAt(match, west, TestCarts.Ore)));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.CartsOf(match).Single(cart => cart.Line == line).Activity == CartActivity.WaitsForKeep, 60f));
    }

    public enum Accident
    {
        RoadCut,
        TargetGone,
        SourceGone,
        PullerGone,
        LineGone,
        CartGone,
    }

    /// <summary>Whatever happens to a loaded Cart on its way: its Goods come in somewhere, but for those of a destroyed Cart: a part burns and the rest lies there.</summary>
    [Theory]
    [InlineData(Accident.RoadCut)]
    [InlineData(Accident.TargetGone)]
    [InlineData(Accident.SourceGone)]
    [InlineData(Accident.PullerGone)]
    [InlineData(Accident.LineGone)]
    [InlineData(Accident.CartGone)]
    public void ALoadedCartBringsItsGoodsInWhateverHappens(Accident accident)
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => state.Load != null && state.Position.X > 2f, 60f), TestCarts.Describe(state));
        Assert.True(state.IsOnRoad);
        TestColonies.WorkerBeside(match, west, new Vector3(0f, 0f, 3f));

        EntityId puller = state.Puller;
        EntityId goal = accident is Accident.TargetGone ? west : east;
        switch (accident)
        {
            case Accident.RoadCut:
                for (float ahead = -1f; ahead <= 8f; ahead++)
                {
                    (int x, int z) = TestRoads.CellOf(match, state.Position with { X = state.Position.X + ahead });
                    match.Roads!.Set(match.Roads.IndexOf(x, z), default);
                }

                TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
                Assert.True(state is { IsOnRoad: false, Amount: 20 }, $"The Cart is on the {state.Place} with {state.Amount}.");
                TestRoads.Lay(match, Simulation.Roads.RoadKind.Dirt, new Vector3(-7.5f, 0f, 14.5f), new Vector3(15.5f, 0f, 14.5f));
                break;
            case Accident.LineGone:
                TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, SideId.Cyan, line));
                break;
            case Accident.CartGone:
                EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, state.Position + new Vector3(6f, 0f, -6f));
                match.GetUnit(robot).Weapon!.Ammo = 10;
                state.Hp = 1;
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [robot], cart)).Rejection);
                Assert.True(TestMatches.RunUntil(match, () => !state.IsAlive, 30f), TestCarts.Describe(state));
                break;
            default:
                EntityId victim = accident switch { Accident.TargetGone => east, Accident.SourceGone => west, _ => state.Puller };
                TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, victim));
                break;
        }

        int before = accident == Accident.TargetGone ? TestCarts.HeldAt(match, west, TestCarts.Wood) : 0;
        if (accident == Accident.CartGone)
        {
            long burned = match.Stores!.Ledger[GoodsFlow.LostWithCart, match.Stores.IndexOf(TestCarts.Wood)];
            Assert.InRange(burned, 1, 19);
            Assert.Equal(20 - burned, Assert.Single(match.Piles).Amount);
            Assert.True(match.GetUnit(puller).IsAlive);
            return;
        }

        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, goal, TestCarts.Wood) == before + 20, 90f),
            TestCarts.Describe(state));
        Assert.True(TestMatches.RunUntil(match, () => state.Load == null, 1f));
    }

    /// <summary>
    /// A Cart that lost its Depot brings its load where its road leads: not to a nearer one with a road of its own, and to another when the
    /// road to the first is cut under way.
    /// </summary>
    [Fact]
    public void ALoadedCartGoesOnlyToADepotItsRoadLeadsTo()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId apart = TestCarts.AddDepot(match, new Vector3(4f, 0f, 6f), TestCarts.Ore, 1);
        EntityId joined = TestCarts.AddDepot(match, new Vector3(12f, 0f, 20f), TestCarts.Ore, 1);
        TestMatches.RunTicks(match, 1);
        TestRoads.Lay(match, Simulation.Roads.RoadKind.Dirt, new Vector3(0.5f, 0f, 2.5f), new Vector3(7.5f, 0f, 2.5f));
        TestRoads.Lay(match, Simulation.Roads.RoadKind.Dirt, new Vector3(12.5f, 0f, 15.5f), new Vector3(12.5f, 0f, 17.5f));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => state.Load != null && state.Position.X > 5f, 60f), TestCarts.Describe(state));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, east));
        Assert.True(TestMatches.RunUntil(match, () => state.Goal == joined && match.Stores!.HaulOf(cart)?.To == joined, 10f), TestCarts.Describe(state));

        (int x, int z) = TestRoads.CellOf(match, new Vector3(12.5f, 0f, 16.5f));
        match.Roads!.Set(match.Roads.IndexOf(x, z), default);

        int before = TestCarts.HeldAt(match, west, TestCarts.Wood);
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, west, TestCarts.Wood) == before + 20, 90f), TestCarts.Describe(state));
        Assert.Equal((0, 0), (TestCarts.HeldAt(match, apart, TestCarts.Wood), match.Stores!.At(joined)!.Depot!.Coming(match.Stores.IndexOf(TestCarts.Wood))));
    }

    /// <summary>A Cart that lost its Worker and its line while it was loaded doesn't keep the Goods and the room reserved for ever.</summary>
    [Fact]
    public void ACartWithoutALineLetsGoOfWhatItWasLoading()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId line = TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.HaulOf(cart) is { IsPickedUp: false }, 30f), TestCarts.Describe(state));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [state.Puller], state.Position + new Vector3(2f, 0f, 4f), 0f, 0.4f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.RemoveLine, SideId.Cyan, line));

        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.HaulOf(cart) == null && state.Load == null, 40f), TestCarts.Describe(state));
        Assert.Equal(100, match.Stores!.FetchableAt(west, TestCarts.Wood));
    }

    /// <summary>A Cart Yard makes what its Side asks for from its tray, and what breaks on the road is pushed aside by whoever pulls it and mended.</summary>
    [Fact]
    public void ACartYardMakesCartsAndMendsBrokenOnes()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId yard = match.AddBuilding(SideId.Cyan, TestCarts.CartYard, new Vector3(4f, 0f, -14f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.SetCartQueue, SideId.Cyan, yard, 1));
        GoodAmounts wanted = match.Stores!.LimitsOf(match.Stores.At(yard)!.InTray!);
        Assert.True(wanted[TestColonies.Planks] >= match.Mode.Carts!.Price[TestColonies.Planks]);
        match.StageGoods(yard, StoreRole.InTray, wanted);
        int carts = match.Fleet!.Carts.Count;
        Assert.True(TestMatches.RunUntil(match, () => match.Fleet.Carts.Count == carts + 1, match.Mode.Carts.BuildSeconds + 2f));

        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState state = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => state.Load != null && state.Position.X > 0f, 60f), TestCarts.Describe(state));
        state.BreakIn = 0.1f;
        Assert.True(TestMatches.RunUntil(match, () => state.IsBroken, 5f));
        Assert.True(TestMatches.RunUntil(match, () => !state.IsOnRoad, match.Mode.Carts.PushSeconds + 1f));
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestCarts.Wood) == 20, 60f), TestCarts.Describe(state));
    }

    /// <summary>What Carts bring stops short of the room for what haulers bring, or else a workshop beside a Depot full of Wood could never clear its tray.</summary>
    [Fact]
    public void ADepotKeepsRoomForEachGoodThatComesToIt()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots();
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(18f, 0f, 20f));
        GoodsStore depot = match.Stores!.At(east)!.Depot!;
        match.StageGoods(east, StoreRole.Depot, [new GoodAmount(TestCarts.Wood, depot.FreeRoom - match.Mode.Stores!.RoomPerGood)]);
        match.StageGoods(mill, StoreRole.InTray, match.Stores.LimitsOf(match.Stores.At(mill)!.InTray!));
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 4)]);
        int wood = TestCarts.HeldAt(match, east, TestCarts.Wood);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.Equal((wood, null), (TestCarts.HeldAt(match, east, TestCarts.Wood), TestCarts.CartOf(match, cart).Load));

        TestColonies.WorkerBeside(match, east, new Vector3(0f, 0f, 3f));
        match.Stores.At(east)!.Haulers = 1;
        Assert.True(TestMatches.RunUntil(match, () => TestCarts.HeldAt(match, east, TestColonies.Planks) == 4, 30f));
    }

    /// <summary>With few Planks about, a Cart Yard gets its own before a workshop nearer the Depot does: a broken Cart may be why there are few.</summary>
    [Fact]
    public void WhatMendsABrokenCartIsBroughtBeforeWhatWorkshopsLack()
    {
        (Match match, EntityId west, _, EntityId cart) = TestCarts.TwoDepots();
        match.AddBuilding(SideId.Cyan, new DefinitionId("toolmaker"), new Vector3(-10f, 0f, 20f));
        EntityId yard = match.AddBuilding(SideId.Cyan, TestCarts.CartYard, new Vector3(-10f, 0f, 6f));
        TestRoads.Lay(match, Simulation.Roads.RoadKind.Dirt, new Vector3(-7.5f, 0f, 6.5f), new Vector3(-7.5f, 0f, 20.5f));
        match.StageGoods(west, StoreRole.Depot, match.Mode.Carts!.RepairPrice);
        TestCarts.CartOf(match, cart).IsBroken = true;
        TestMatches.RunTicks(match, 1);
        TestColonies.WorkerBeside(match, west, new Vector3(1f, 0f, 3f));
        match.Stores!.At(west)!.Haulers = 1;

        Assert.True(TestMatches.RunUntil(match, () => match.Stores.Hauls.Any(haul => haul.Good == TestColonies.Planks), 5f));
        Assert.Equal(yard, match.Stores.Hauls.First(haul => haul.Good == TestColonies.Planks).To);
        Assert.True(TestMatches.RunUntil(match, () => !TestCarts.CartOf(match, cart).IsBroken, 60f), TestCarts.Describe(TestCarts.CartOf(match, cart)));
    }

    /// <summary>A rival sees a Cart that its Team sees, with what is on it, and nothing of where it goes, what its Side keeps or where it waits.</summary>
    [Fact]
    public void ARivalSeesACartButNothingOfItsLine()
    {
        (Match match, EntityId west, EntityId east, EntityId cart) = TestCarts.TwoDepots(fogOfWar: true);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetKeep(SideId.Cyan, west, TestCarts.Wood, 5));
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Empty(Sent(match, SideId.Orange).Carts!.Carts);

        Vector3 at = TestCarts.CartOf(match, cart).Position;
        match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), at + new Vector3(0f, 0f, 2f));
        TestMatches.RunTicks(match, 2);

        MatchView theirs = Sent(match, SideId.Orange);
        Assert.Null(Assert.Single(theirs.Carts!.Carts).Detail);
        Assert.Empty(theirs.Carts.Lines);
        Assert.Empty(theirs.Buildings.SelectMany(building => building.Stores).SelectMany(store => store.Keeps));
        MatchView ours = Sent(match, SideId.Cyan);
        Assert.Equal(west, Assert.Single(ours.Carts!.Lines).From);
        Assert.Equal(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Carts, ours.Carts);
    }

    private static MatchView Sent(Match match, SideId to)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(to)));
        using PacketReader reader = new(writer.ToArray());
        return MatchViewCodec.Read(reader);
    }
}
