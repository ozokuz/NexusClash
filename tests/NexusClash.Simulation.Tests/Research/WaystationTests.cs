using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Posts with a shelf (<see cref="ShelfRecord"/>): a line of them carries Goods farther than any circle reaches.</summary>
public sealed class WaystationTests
{
    private static readonly DefinitionId _post = new("waystation");
    private static readonly DefinitionId _wood = new("wood");

    [Fact]
    public void ALineOfPostsFeedsABuildingFarOutsideTheCircle()
    {
        Match match = TestColonies.Begin(haulers: 4);
        EntityId hq = TestColonies.HqOf(match);
        Vector3 home = match.GetBuilding(hq).Position;
        EntityId near = match.AddBuilding(SideId.Cyan, _post, home + new Vector3(0f, 0f, 11f));
        EntityId far = match.AddBuilding(SideId.Cyan, _post, home + new Vector3(0f, 0f, 22f));
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, home + new Vector3(0f, 0f, 27f));
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(_wood, 60)]);
        TestResearch.Run(match, 20);
        Assert.Equal(0, On(match, near)[_wood]); // It takes only what its player chose.

        Assert.Equal(OrderRejection.None, Stock(match, near, _wood));
        Assert.Equal(OrderRejection.None, Stock(match, far, _wood));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, mill, StoreRole.InTray)[_wood] >= 4, 240f));

        // Off the list, what lies there goes back in.
        Assert.Equal(OrderRejection.None, Stock(match, near, _wood, false));
        Assert.True(TestMatches.RunUntil(match, () => On(match, near).Total == 0, 60f));
    }

    [Fact]
    public void AShelfHasRoomForThreeGoodsAndFightersFillUpFromIt()
    {
        Match match = TestColonies.Begin();
        EntityId post = match.AddBuilding(SideId.Cyan, _post, new Vector3(0f, 0f, 12f));
        foreach (DefinitionId good in new[] { _wood, TestColonies.Planks, TestColonies.Stone })
        {
            Assert.Equal(OrderRejection.None, Stock(match, post, good));
        }

        Assert.Equal(OrderRejection.ShelfFull, Stock(match, post, new DefinitionId("metal")));
        Assert.Equal(OrderRejection.AlreadySet, Stock(match, post, _wood));
        Assert.Equal(OrderRejection.TakesNoGoods, Stock(match, TestColonies.HqOf(match), _wood));
        match.StageGoods(post, StoreRole.Shelf, [new GoodAmount(TestColonies.Planks, 5)]);
        Assert.Equal(5, match.Stores!.TakeSupply(post, TestColonies.Planks, 9));
        match.Stores.Note(GoodsFlow.Used, [new GoodAmount(TestColonies.Planks, 5)]);
    }

    /// <summary>It has no lock: an enemy fighter who stands there alone for a while has it, with all that lies on it.</summary>
    [Fact]
    public void AnArmyTakesAPostThatNobodyDefends()
    {
        Match match = TestColonies.Begin();
        EntityId post = match.AddBuilding(SideId.Cyan, _post, new Vector3(0f, 0f, 12f));
        Stock(match, post, _wood);
        match.StageGoods(post, StoreRole.Shelf, [new GoodAmount(_wood, 9)]);
        DefinitionId fighter = match.Definitions.Units.First(unit => unit.IsCombatUnit).Id;
        EntityId guard = match.SpawnUnit(SideId.Cyan, fighter, new Vector3(2.5f, 0f, 12f));
        EntityId raider = match.SpawnUnit(SideId.Orange, fighter, new Vector3(-2.5f, 0f, 12f));
        int seconds = match.Definitions.GetBuilding(_post).Shelf!.TakenAfterSeconds;
        TestResearch.Run(match, 2);
        Assert.Equal(SideId.Cyan, match.GetBuilding(post).Side);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, guard));

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(post).Side == SideId.Orange, seconds + 2f, events));
        Assert.Equal(SideId.Orange, Assert.Single(events.OfType<PostTaken>()).By);
        Assert.Equal(9, On(match, post)[_wood]);
        Assert.True(match.GetUnit(raider).IsAlive);
    }

    private static GoodAmounts On(Match match, EntityId post) => TestColonies.In(match, post, StoreRole.Shelf);

    private static OrderRejection Stock(Match match, EntityId post, DefinitionId good, bool isOn = true) => TestResearch.Give(match, MatchOrder.StockShelf(SideId.Cyan, post, good, isOn));
}
