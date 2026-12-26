using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>
/// Waste in Long Combined: it stops who makes it until haulers have somewhere to bring it, and lies on heaps until a recipe wants it. As
/// in <see cref="ColonyTests"/>, every tick also checks that no Goods appear or vanish.
/// </summary>
public sealed class WasteTests
{
    private static readonly DefinitionId _heap = new("waste_heap");
    private static readonly DefinitionId _slag = new("slag");
    private static readonly DefinitionId _sawdust = new("sawdust");
    private static readonly DefinitionId _bricks = new("bricks");

    [Fact]
    public void WhoNeverDealsWithSlagStopsAndAMarkedCellHelps()
    {
        Match match = TestColonies.Begin(haulers: 2);
        EntityId hq = TestColonies.HqOf(match);
        EntityId smelter = Crewed(match, ShippedElarans.Smelter, new Vector3(-9f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(new DefinitionId("rations"), 40)]);
        match.StageGoods(smelter, StoreRole.InTray, [new GoodAmount(ShippedGoods.Ore, 100), new GoodAmount(ShippedGoods.Wood, 100)]);
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(_slag, WasteShareOf(match, hq))]);

        Assert.True(TestMatches.RunUntil(match, () => match.WhyStopped(match.GetBuilding(smelter))?.Steps[0].Kind == ReasonKind.OutTrayFull, 300f));
        Standstill why = match.WhyStopped(match.GetBuilding(smelter))!;
        Assert.Equal([(ReasonKind.OutTrayFull, smelter), (ReasonKind.WasteUnwanted, hq)], why.Steps.Select(step => (step.Kind, step.At)));
        Assert.Equal((_slag, StandstillWeight.Stuck), (why.Cause.Good!.Value, why.Weight));
        Assert.Equal(ReasonKind.WasteUnwanted, match.WhyStopped(match.GetBuilding(hq))!.Cause.Kind);

        EntityId heap = MarkHeap(match, new Vector3(-20f, 0f, 9.5f));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, heap, StoreRole.Heap)[_slag] > 0, 60f));
        Assert.Null(match.WhyStopped(match.GetBuilding(smelter)));
        Assert.Null(match.WhyStopped(match.GetBuilding(hq)));
    }

    /// <summary>A new player meets waste only later: a Sawmill and a Smelter that never lack anything run for ten minutes before their HQ takes no more of it.</summary>
    [Fact]
    public void TheHqTakesTheWasteOfTheFirstTenMinutes()
    {
        Match match = TestColonies.Begin(haulers: null);
        EntityId[] makers = [Crewed(match, TestColonies.Sawmill, new Vector3(-13f, 0f, -8f)), Crewed(match, ShippedElarans.Smelter, new Vector3(-13f, 0f, 8f))];
        GoodAmounts opening = TestMatches.GoodsOf(match, SideId.Cyan);

        for (int second = 0; second < 600; second++)
        {
            foreach (EntityId maker in makers)
            {
                GoodAmounts needs = match.ActiveRecipeOf(match.GetBuilding(maker))!.Inputs;
                match.StageGoods(maker, StoreRole.InTray, [.. needs.Where(need => TestColonies.In(match, maker, StoreRole.InTray)[need.Good] < need.Amount)]);
            }

            // What was made is put to use.
            GoodAmounts now = TestMatches.GoodsOf(match, SideId.Cyan);
            match.Goods.TryCharge(SideId.Cyan, GoodsContext.SideWide, [.. now.Where(made => made.Good == TestColonies.Planks || made.Good == ShippedGoods.Metal)
                .Select(made => made with { Amount = SimMath.Max(0, made.Amount - opening[made.Good]) })]);
            TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            Assert.All(makers, maker => Assert.NotEqual(ReasonKind.WasteUnwanted, match.WhyStopped(match.GetBuilding(maker))?.Cause.Kind));
        }

        Assert.True(TestMatches.GoodsOf(match, SideId.Cyan)[_slag] > 50);
    }

    /// <summary>Marks are free, so only so many may lie empty, or they would do as walls and lookouts.</summary>
    [Fact]
    public void NobodyMarksHeapAfterHeapWhileTheyLieEmpty()
    {
        Match match = TestColonies.Begin();
        int most = match.Definitions.GetBuilding(_heap).MaxEmpty;
        EntityId[] heaps = [.. Enumerable.Range(0, most).Select(heap => MarkHeap(match, new Vector3(-20f + (2f * heap), 0f, 12f)))];
        Vector3 next = new(-20f, 0f, 15f);
        Assert.Equal(PlacementRejection.HeapsLieEmpty, PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, _heap, next).Rejection);
        Assert.Equal(OrderRejection.HeapsLieEmpty, TestMatches.Place(match, SideId.Cyan, _heap, next).Rejection);

        match.StageGoods(heaps[0], StoreRole.Heap, [new GoodAmount(_slag, 1)]);
        MarkHeap(match, next);
    }

    /// <summary>One heap takes one kind of waste, and nobody can wish it away.</summary>
    [Fact]
    public void AHeapOfSlagBecomesBricksAndThenTakesOtherWaste()
    {
        Match match = TestColonies.Begin(haulers: 4);
        EntityId heap = MarkHeap(match, new Vector3(-20f, 0f, 9.5f));
        match.StageGoods(heap, StoreRole.Heap, [new GoodAmount(_slag, 6)]);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-14f, 0f, -8f));
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(_sawdust, 5)]);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.Equal([new GoodAmount(_slag, 6)], TestColonies.In(match, heap, StoreRole.Heap));
        Assert.Equal(OrderRejection.HeapNotEmpty, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, heap).Rejection);

        EntityId brickworks = Crewed(match, new DefinitionId("brickworks"), new Vector3(-10f, 0f, 6f));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, brickworks, new DefinitionId("brickworks_slag_coal"))).Succeeded);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(new DefinitionId("coal"), 10)]);
        int before = TestMatches.GoodsOf(match, SideId.Cyan)[_bricks];
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[_bricks] == before + 4, 120f));

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, heap, StoreRole.Heap)[_sawdust] == 5, 60f));
    }

    [Fact]
    public void ADestroyedHeapOfSawdustBurnsWhatStandsBesideItAndSlagDoesNot()
    {
        Assert.Equal((true, false), (Burns(_sawdust), Burns(_slag)));

        static bool Burns(DefinitionId waste)
        {
            Match match = TestColonies.Begin(fogOfWar: true);
            EntityId heap = MarkHeap(match, new Vector3(-7.5f, 0f, 0.5f));
            EntityId near = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-10f, 0f, 0f));
            EntityId far = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-10f, 0f, 12f));
            match.StageGoods(heap, StoreRole.Heap, [new GoodAmount(waste, 20)]);
            Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.DebugDestroy, heap).Succeeded);
            List<TickEvent> events = CombatTestMatches.RunTicksCollecting(match, 2);

            // A rival who sees none of it isn't told where it burns.
            Assert.Equal(events.OfType<BuildingBurned>().Count(), Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Cyan))).OfType<BuildingBurned>().Count());
            Assert.Empty(Observer.FilterEvents(events, null, Observer.Observe(match, Viewer.Of(SideId.Orange))).OfType<BuildingBurned>());
            Assert.Equal(match.Definitions.GetBuilding(TestColonies.Sawmill).MaxHp, match.GetBuilding(far).Hp);
            return match.GetBuilding(near).Hp < match.GetBuilding(far).Hp;
        }
    }

    [Fact]
    public void ABotMarksOneHeapBeforeItsHqTakesNoMoreWasteAndItsHaulersFillIt()
    {
        Match match = TestColonies.Begin(haulers: 2);
        EntityId hq = TestColonies.HqOf(match);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        runner.Run(10 * TickRate.TicksPerSecond);
        Assert.DoesNotContain(match.Buildings, building => building.Definition == _heap);

        // So much that the HQ has room again once one heap is full.
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(_slag, WasteShareOf(match, hq) * 4 / 5)]);
        runner.Run(150 * TickRate.TicksPerSecond);

        BuildingState heap = Assert.Single(match.Buildings, building => building.Definition == _heap);
        Assert.True(TestColonies.In(match, heap.Id, StoreRole.Heap)[_slag] > 0, "Nobody brought anything there.");
    }

    private static int WasteShareOf(Match match, EntityId depot)
    {
        BuildingStores stores = match.Stores!.At(depot)!;
        return stores.Depot!.LimitOf(match.Stores.IndexOf(_slag));
    }

    /// <summary>It costs nothing and is there at once.</summary>
    private static EntityId MarkHeap(Match match, Vector3 at)
    {
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, _heap, at);
        Assert.True(placed.Succeeded, $"The heap was refused: {placed.Rejection}.");
        Assert.False(match.GetBuilding(placed.Created).IsUnderConstruction);
        return placed.Created;
    }

    private static EntityId Crewed(Match match, DefinitionId building, Vector3 at)
    {
        EntityId placed = match.AddBuilding(SideId.Cyan, building, at);
        TestColonies.Crew(match, placed);
        return placed;
    }
}
