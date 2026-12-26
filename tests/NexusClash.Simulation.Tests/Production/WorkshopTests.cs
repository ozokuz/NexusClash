using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>What a player does to a workplace in Long Combined beyond choosing its recipe: long shifts, Tools and the two upgrades.</summary>
public sealed class WorkshopTests
{
    private static readonly DefinitionId _tools = new("tools");
    private static readonly DefinitionId _slag = new("slag");

    /// <summary>They rest as long as they overworked, wherever they are, and a fresh crew in their place works at once.</summary>
    [Fact]
    public void WhoWorkedALongShiftRestsAsLongAlsoWhenTheCrewChanges()
    {
        Match match = TestColonies.Begin();
        EntityId mill = StockedMill(match);
        EntityId[] tired = Crew(match, mill);
        float normal = ProgressIn(match, mill, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetLongShift(SideId.Cyan, mill, true)).Succeeded);
        Assert.Equal(normal * match.Mode.Workshops!.LongShiftSpeed, ProgressIn(match, mill, 1), 0.001f);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        int owed = TicksToRest(match, mill);
        Assert.InRange(owed, 19 * TickRate.TicksPerSecond, 21 * TickRate.TicksPerSecond);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetLongShift(SideId.Cyan, mill, false)).Succeeded);
        Assert.Equal(0f, ProgressIn(match, mill, 5));
        Standstill why = match.WhyStopped(match.GetBuilding(mill))!;
        Assert.Equal((ReasonKind.CrewRests, StandstillWeight.Mild), (why.Cause.Kind, why.Weight));
        BuildingView shown = Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(each => each.Id == mill);
        Assert.Equal(ProductionBlock.CrewResting, shown.Detail!.AutomaticFactory!.Block);

        // Others work at once. The tired ones are as tired in their next building.
        EntityId other = StockedMill(match, 10f);
        TestOrders.OnBuilding(match, MatchOrderKind.ReleaseCrew, mill);
        TestMatches.RunTicks(match, 2);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, tired, other).Succeeded);
        Crew(match, mill);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, other, tired), 15f));
        Assert.True(ProgressIn(match, mill, 1) > 0f);
        Assert.Equal(0f, ProgressIn(match, other, 1));

        int left = TicksToRest(match, other);
        Assert.InRange(left, 1, owed);
        TestMatches.RunTicks(match, left - 1);
        Assert.Equal(0f, match.GetBuilding(other).AutomaticFactory!.Elapsed);
        TestMatches.RunTicks(match, 3);
        Assert.True(match.GetBuilding(other).AutomaticFactory!.Elapsed > 0f);
    }

    [Fact]
    public void ToolsSpeedUpAFactoryAndWearOut()
    {
        Match match = TestColonies.Begin(haulers: 2);
        WorkshopsRecord rules = match.Mode.Workshops!;
        EntityId mill = StockedMill(match);
        Crew(match, mill);
        float bare = ProgressIn(match, mill, 1);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetTools(SideId.Cyan, mill, true)).Succeeded);
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_tools, 1)]);
        Assert.Equal(1, TestMatches.GoodsOf(match, SideId.Cyan)[_tools]);

        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(mill).Works.HasToolsNow, 60f));
        Assert.Equal(bare * rules.ToolsSpeed, ProgressIn(match, mill, 1), 0.001f);
        AutomaticFactoryState cycle = match.GetBuilding(mill).AutomaticFactory!;
        int batches = 0;
        float last = cycle.Elapsed;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            batches += cycle.Elapsed < last ? 1 : 0;
            last = cycle.Elapsed;
            return !match.GetBuilding(mill).Works.HasToolsNow;
        }, 200f));

        Assert.Equal(rules.BatchesPerTools, batches);
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan)[_tools]);
        Assert.Equal((ReasonKind.NoTools, StandstillWeight.Mild), (match.WhyStopped(match.GetBuilding(mill))!.Cause.Kind, match.WhyStopped(match.GetBuilding(mill))!.Weight));
        Assert.Equal(bare, ProgressIn(match, mill, 1), 0.001f);
    }

    /// <summary>The Smelter burns Wood here, two pieces a batch: a Cleaner one goes with one less in every other batch.</summary>
    [Fact]
    public void ACleanerSmelterLeavesNoSlagAndBurnsLess()
    {
        Match match = TestColonies.Begin();
        EntityId smelter = Smelter(match);
        Upgrade(match, smelter, MatchOrderKind.MakeCleaner);
        Assert.Equal(OrderRejection.AlreadyCleaner, TestOrders.OnBuilding(match, MatchOrderKind.MakeCleaner, smelter).Rejection);
        Assert.Equal(OrderRejection.AlreadyCleaner, TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, smelter).Rejection);
        GoodAmounts before = TestColonies.In(match, smelter, StoreRole.InTray);

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, smelter, StoreRole.OutTray)[ShippedGoods.Metal] >= 8, 90f));

        GoodAmounts after = TestColonies.In(match, smelter, StoreRole.InTray);
        GoodAmounts needs = match.ActiveRecipeOf(match.GetBuilding(smelter))!.Inputs;
        int batches = (before[ShippedGoods.Ore] - after[ShippedGoods.Ore]) / needs[ShippedGoods.Ore];
        Assert.Equal((needs[ShippedGoods.Wood] * batches) - (batches / match.Mode.Workshops!.Cleaner!.FuelSavedEvery), before[ShippedGoods.Wood] - after[ShippedGoods.Wood]);
        Assert.Equal(0, TestColonies.In(match, smelter, StoreRole.OutTray)[_slag]);
    }

    /// <summary>It needs power for its machines, where the small one was heated by hand.</summary>
    [Fact]
    public void ABiggerSmelterTakesMoreCrewAndMakesAsMuchMore()
    {
        Match match = TestColonies.Begin();
        TestPower.Add(match, TestPower.Pylon, -9f, 5f);
        TestPower.Add(match, TestPower.Pylon, -2f, 5f);
        TestPower.AddGenerator(match, 2f, 5f);
        EntityId smelter = Smelter(match);
        int places = match.PlacesOf(match.GetBuilding(smelter));
        float before = ProgressIn(match, smelter, 1);
        int crew = match.UnitsInsideOf(smelter).Count;

        Upgrade(match, smelter, MatchOrderKind.MakeBigger);
        BiggerRecord bigger = match.Mode.Bigger!;
        Assert.Equal(bigger.CrewTimes * places, match.PlacesOf(match.GetBuilding(smelter)));
        TestMatches.RunUntil(match, () => match.GetBuilding(smelter).AutomaticFactory!.Elapsed > 0f, 5f);
        Assert.True(ProgressIn(match, smelter, 1) < before - 0.001f);
        Crew(match, smelter);
        TestMatches.RunUntil(match, () => match.UnitsInsideOf(smelter).Count == bigger.CrewTimes * crew, 15f);
        Assert.Equal(before, ProgressIn(match, smelter, 1), 0.001f);

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, smelter, StoreRole.OutTray)[ShippedGoods.Metal] > 0, 30f));
        GoodAmounts small = match.Definitions.RecipesOf(ShippedElarans.Smelter).First(recipe => recipe.Id == match.ActiveRecipeOf(match.GetBuilding(smelter))!.Id).Outputs;
        Assert.Equal((bigger.Times * small[ShippedGoods.Metal], bigger.Times * small[_slag]), (TestColonies.In(match, smelter, StoreRole.OutTray)[ShippedGoods.Metal], TestColonies.In(match, smelter, StoreRole.OutTray)[_slag]));
    }

    [Fact]
    public void OnlyWorkplacesTakeTheseOrdersAndAGuestSeesWhatTheyDid()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId pylon = match.AddBuilding(SideId.Cyan, new DefinitionId("pylon"), new Vector3(0f, 0f, 14f));
        EntityId mill = StockedMill(match);
        Crew(match, mill);
        Assert.Equal(OrderRejection.NoCrewToOverwork, TestOrders.OnBuilding(match, MatchOrderKind.SetLongShift, pylon, 1).Rejection);
        Assert.Equal(OrderRejection.UsesNoTools, TestOrders.OnBuilding(match, MatchOrderKind.SetTools, hq, 1).Rejection);
        Assert.Equal(OrderRejection.CannotBeCleaner, TestOrders.OnBuilding(match, MatchOrderKind.MakeCleaner, hq).Rejection);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        Assert.Equal(OrderRejection.NotAffordable, TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, mill).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.SetLongShift, SideId.Orange, mill, 1).Rejection);

        TestOrders.OnBuilding(match, MatchOrderKind.SetLongShift, mill, 1);
        TestOrders.OnBuilding(match, MatchOrderKind.SetTools, mill, 1);
        match.StageGoods(hq, StoreRole.Depot, match.Definitions.GetBuilding(TestColonies.Sawmill).Cost);
        TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, mill);
        TestMatches.RunTicks(match, 2);

        MatchView sent = Observer.Observe(match, Viewer.Of(SideId.Cyan)) with { Fog = null };
        BuildingView view = MatchSnapshot.Decode(MatchSnapshot.Encode(sent, [])).View.Buildings.Single(each => each.Id == mill);
        Assert.Equal((UpgradeKind.Bigger, true), (view.Upgrade!.Kind, view.Upgrade.SecondsLeft > 0f));
        Assert.Equal((true, true), (view.Detail!.Workshop!.IsLongShift, view.Detail.Workshop.UsesTools));
        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Orange)).Buildings.Single(each => each.Id == mill).Detail);
    }

    private static int TicksToRest(Match match, EntityId building) => match.UnitsInsideOf(building).Min(unit => unit.TicksToRest);

    private static EntityId StockedMill(Match match, float z = 0f)
    {
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-9f, 0f, z));
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 400)]);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetTraySize(SideId.Cyan, mill, TraySize.Hoard));
        return mill;
    }

    private static EntityId Smelter(Match match)
    {
        EntityId smelter = match.AddBuilding(SideId.Cyan, ShippedElarans.Smelter, new Vector3(-9f, 0f, 0f));
        match.StageGoods(smelter, StoreRole.InTray, [new GoodAmount(ShippedGoods.Ore, 200), new GoodAmount(ShippedGoods.Wood, 200)]);
        Assert.Equal("smelter_wood", match.ActiveRecipeOf(match.GetBuilding(smelter))!.Id.Value);
        Crew(match, smelter);
        return smelter;
    }

    private static void Upgrade(Match match, EntityId building, MatchOrderKind kind)
    {
        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, match.Definitions.GetBuilding(match.GetBuilding(building).Definition).Cost);
        OrderOutcome done = TestOrders.OnBuilding(match, kind, building);
        Assert.True(done.Succeeded, $"{kind} was refused: {done.Rejection}.");
        Assert.Equal(0f, ProgressIn(match, building, 5));
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(building).Works.IsClosed, 61f));
    }

    /// <summary>Two more Workers go in.</summary>
    private static EntityId[] Crew(Match match, EntityId building)
    {
        EntityId[] crew = TestColonies.Crew(match, building);
        TestMatches.RunTicks(match, 2);
        return crew;
    }

    /// <summary>How far <paramref name="building"/> gets with its batch in so many ticks, none of which ends one.</summary>
    private static float ProgressIn(Match match, EntityId building, int ticks)
    {
        TestMatches.RunUntil(match, () => match.GetBuilding(building).AutomaticFactory!.Elapsed < 5f, 5f);
        float before = match.GetBuilding(building).AutomaticFactory!.Elapsed;
        TestMatches.RunTicks(match, ticks);
        return match.GetBuilding(building).AutomaticFactory!.Elapsed - before;
    }
}
