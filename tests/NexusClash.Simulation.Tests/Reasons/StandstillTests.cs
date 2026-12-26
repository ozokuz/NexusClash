using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Reasons;

/// <summary>A building that stands still says why, down to what the player can do about it. Where Orders are offered, the tests give the first one and see that it helps.</summary>
public sealed class StandstillTests
{
    private static readonly DefinitionId _toolmaker = new("toolmaker");
    private static readonly DefinitionId _tools = new("tools");
    private static readonly DefinitionId _metal = new("metal");
    private static readonly DefinitionId _woodStation = new("wood_station");

    [Fact]
    public void WhatNobodyMakesLeadsToTheDepositOnlyOnceTheTeamHasFoundIt()
    {
        Match match = TestColonies.Begin(fogOfWar: true, haulers: null);
        EntityId mill = CrewedMill(match);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId trees = match.AddDeposit(ShippedGoods.Wood, new Vector3(24f, 0f, 24f), 500);
        TestMatches.RunTicks(match, 2);

        Standstill unknown = Why(match, mill)!;
        AssertChain(unknown, (ReasonKind.LacksGood, mill), (ReasonKind.NoStation, EntityId.None));
        Assert.Equal(StandstillWeight.Stuck, unknown.Weight);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugExploreMap(SideId.Cyan));
        AssertChain(Why(match, mill)!, (ReasonKind.LacksGood, mill), (ReasonKind.NoStation, trees));
    }

    [Fact]
    public void WhatLiesAtTheHqWithoutHaulersIsBroughtByTheOrderItOffers()
    {
        Match match = TestColonies.Begin(haulers: 0);
        EntityId hq = TestColonies.HqOf(match);
        EntityId mill = CrewedMill(match);

        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.LacksGood, mill), (ReasonKind.LiesAt, hq), (ReasonKind.NoHaulersWanted, hq));
        Assert.Equal(why, Shown(match, mill));

        GiveHelp(match, why);
        TestMatches.RunTicks(match, Match.ShownReasonTicks);
        Assert.NotEqual(ReasonKind.NoHaulersWanted, Shown(match, mill)?.Cause.Kind);
        Assert.True(TestMatches.RunUntil(match, () => Why(match, mill)?.Cause.Kind == ReasonKind.OnItsWay, 5f));
        Assert.Equal(StandstillWeight.Passing, Why(match, mill)!.Weight);
        Assert.True(TestMatches.RunUntil(match, () => Why(match, mill) == null, 40f));
    }

    /// <summary>What the Bill lacks lies in the HQ itself, and somebody still has to bring it over.</summary>
    [Fact]
    public void AnHqWithABillSaysWhatThatLacksAndWhy()
    {
        Match match = TestColonies.Begin(haulers: 0, tier: LongTiers.Outpost);
        match.StageSafeStorms(SideId.Cyan, 1);
        EntityId hq = TestColonies.HqOf(match);
        TestMatches.SetGoods(match, SideId.Cyan, TestTiers.SettlementGoods);
        TestTiers.Feed(match);
        Assert.Null(Why(match, hq));

        TestTiers.Start(match);

        AssertChain(Why(match, hq)!, (ReasonKind.BillLacks, hq), (ReasonKind.LiesAt, hq), (ReasonKind.NoHaulersWanted, hq));
        GiveHelp(match, Why(match, hq)!);
        TestTiers.RunUntilClosed(match);
        Assert.Null(Why(match, hq));
    }

    /// <summary>The Workers of the colony are all far away, so its Depot wants haulers and gets none.</summary>
    [Fact]
    public void AFullTrayWithoutAHaulerOffersToSendAnIdleWorker()
    {
        Match match = TestColonies.Begin(haulers: 2);
        EntityId hq = TestColonies.HqOf(match);
        EntityId mill = CrewedMill(match);
        TestMatches.RunUntil(match, () => match.Stores!.Hauls.Count == 0, 60f);
        EntityId[] others = [.. TestColonies.WorkersOf(match)];
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, others, new Vector3(10f, 0f, 20f), 1f, 0.4f));
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, 60)]);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);

        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.OutTrayFull, mill), (ReasonKind.NoHaulers, hq));
        GiveHelp(match, why);
        Assert.True(TestMatches.RunUntil(match, () => match.Stores!.Hauls.Any(haul => haul.IsPickedUp), 60f));
    }

    [Fact]
    public void WithoutACrewItOffersAnIdleWorkerAndSaysWhenNobodyIs()
    {
        Match match = TestColonies.Begin();
        EntityId mill = Beside(match, TestColonies.Sawmill, 9f);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 8)]);
        TestMatches.RunTicks(match, 1);
        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.NoCrew, mill));

        EntityId[] workers = TestColonies.WorkersOf(match);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, workers, new Vector3(20f, 0f, 20f), 1f, 0.4f));
        AssertChain(Why(match, mill)!, (ReasonKind.NoCrew, mill), (ReasonKind.NobodyIdle, mill));

        GiveHelp(match, why);
        Assert.Equal(StandstillWeight.Passing, Why(match, mill)!.Weight);
        Assert.True(TestMatches.RunUntil(match, () => Why(match, mill) == null, 40f));
    }

    [Fact]
    public void ASitePlacedAheadOfTimeHasASignButIsNoAlarm()
    {
        Match match = TestColonies.Begin(haulers: 4);
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-20f, 0f, 9f)).Created;
        Assert.True(TestMatches.RunUntil(match, () => Why(match, site)?.Steps[0].Kind == ReasonKind.NobodyBuilds, 60f));
        Assert.Equal(StandstillWeight.Mild, Why(match, site)!.Weight);
    }

    /// <summary>The Toolmaker needs Planks, and the Sawmill of this test needs Tools.</summary>
    [Fact]
    public void TwoThatWaitForEachOtherEndTheChainWithOneCause()
    {
        Match match = TestColonies.Begin(haulers: 1, changes: "recipes.sawmill.Inputs.tools=1");
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(new DefinitionId("rations"), 40)]);
        EntityId mill = CrewedMill(match);
        EntityId toolmaker = Beside(match, _toolmaker, 0f, 9f);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 8)]);
        match.StageGoods(toolmaker, StoreRole.InTray, [new GoodAmount(_metal, 4)]);
        Crew(match, toolmaker, 1);

        AssertChain(Why(match, mill)!,
            (ReasonKind.LacksGood, mill), (ReasonKind.MadeAt, toolmaker), (ReasonKind.LacksGood, toolmaker), (ReasonKind.MadeAt, mill), (ReasonKind.WaitsInACircle, mill));
        Assert.Equal(_tools, Why(match, mill)!.Steps[0].Good);
        Assert.Equal(Why(match, mill)!.Cause, Why(match, toolmaker)!.Cause);

        // One cause is one alarm, however many wait for it.
        Alarm alarm = Assert.Single(Alarm.Of(Observer.Observe(match, Viewer.Of(SideId.Cyan))));
        Assert.Equal([mill, toolmaker], alarm.Stopped);
    }

    /// <summary>A chain goes on behind the first building: what the Toolmaker lacks isn't made because nobody gathers.</summary>
    [Fact]
    public void AChainOfThreeEndsAtTheOneThatCanBeHelped()
    {
        Match match = TestColonies.Begin(haulers: 1);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId mill = CrewedMill(match);
        EntityId toolmaker = Beside(match, _toolmaker, 0f, 9f);
        EntityId station = Beside(match, _woodStation, 0f, -9f);
        match.AddDeposit(ShippedGoods.Wood, match.GetBuilding(station).Position + new Vector3(5f, 0f, -5f), 500);
        match.StageGoods(toolmaker, StoreRole.InTray, [new GoodAmount(_metal, 4)]);
        Crew(match, toolmaker, 1);

        Standstill why = Why(match, toolmaker)!;
        AssertChain(why, (ReasonKind.LacksGood, toolmaker), (ReasonKind.MadeAt, mill), (ReasonKind.LacksGood, mill), (ReasonKind.MadeAt, station), (ReasonKind.NobodyGathers, station));
        GiveHelp(match, why);
        Assert.True(TestMatches.RunUntil(match, () => Why(match, toolmaker) == null, 120f));
    }

    [Fact]
    public void AFactionThatCarriesOnRoadsIsToldWhichTwoNoRoadJoins()
    {
        Match match = TestRoads.BeginAtOnce();
        EntityId hq = TestColonies.HqOf(match);
        EntityId mill = CrewedMill(match);
        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.LacksGood, mill), (ReasonKind.LiesAt, hq), (ReasonKind.NoRoad, hq));
        Assert.Equal(mill, why.Cause.Other);

        TestRoads.Lay(match, RoadKind.Dirt, match.GetBuilding(hq).Position, match.GetBuilding(mill).Position);
        AssertChain(Why(match, mill)!, (ReasonKind.LacksGood, mill), (ReasonKind.LiesAt, hq), (ReasonKind.NoHaulersWanted, hq));
    }

    /// <summary>What a later system adds: a kind of reason nobody else knows, in front of the others, at a place and with an Order. A Guest gets it unchanged.</summary>
    [Fact]
    public void ANewReasonNeedsOnlyItsRuleAndNeverNamesWhatTheTeamCannotSee()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId mill = CrewedMill(match);
        EntityId rival = match.AddBuilding(SideId.Orange, TestColonies.Sawmill, new Vector3(24f, 0f, 24f));
        match.Fog.Refresh();
        ReasonRule RuleNaming(EntityId other) => new(QuestionKind.StandsStill, (_, question) =>
            new Answer(new ReasonStep((ReasonKind)60000, question.At) { Other = other, Place = match.GetBuilding(mill).Position }) { Helps = [MatchOrder.SetHaulers(SideId.Cyan, mill, 1)] });

        Assert.Null(match.WhyStopped(match.GetBuilding(mill), [RuleNaming(rival)]));
        Standstill added = match.WhyStopped(match.GetBuilding(mill), [RuleNaming(EntityId.None), .. ReasonRules.All])!;
        AssertChain(added, ((ReasonKind)60000, mill));

        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        ValueList<BuildingView> buildings = [.. view.Buildings.Select(building => building.Id == mill ? building with { Detail = building.Detail! with { Standstill = added } } : building)];
        MatchView sent = view with { Fog = null, Buildings = buildings };
        Assert.Equal(sent, MatchSnapshot.Decode(MatchSnapshot.Encode(sent, [])).View);
    }

    /// <summary>A Depot at the front keeps most of its room for what fighters need: what else its circle makes has only the rest, and the reason says so with a help that works.</summary>
    [Fact]
    public void AFrontDepotNamesTheShareThatIsFull()
    {
        Match match = TestColonies.Begin(changes: "buildings.front_depot.DepotRoom=16");
        EntityId front = Beside(match, new("front_depot"), 40f);
        EntityId mill = Beside(match, TestColonies.Sawmill, 48f);
        match.Stores!.At(front)!.Haulers = 0;
        match.StageGoods(front, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 4)]);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, match.Stores.At(mill)!.OutTray!.LimitOf(match.Stores.IndexOf(TestColonies.Planks)))]);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 4)]);
        Crew(match, mill, 2);
        match.Stores.At(front)!.Haulers = 1;

        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.OutTrayFull, mill), (ReasonKind.FrontShareFull, front));
        TestColonies.WorkerBeside(match, front, new Vector3(-3f, 0f, 0f));
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.Equal(4, TestColonies.In(match, front, StoreRole.Depot).Total);
        GiveHelp(match, why);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, front, StoreRole.Depot).Total > 4, 30f));
    }

    /// <summary>One that would keep its room for what its lines bring even away from the front says that, and offers no help that wouldn't help.</summary>
    [Fact]
    public void AFrontDepotFullOfLinesDoesNotBlameTheFront()
    {
        Match match = TestColonies.Begin(changes: "buildings.front_depot.DepotRoom=16");
        EntityId front = Beside(match, new("front_depot"), 40f);
        EntityId mill = Beside(match, TestColonies.Sawmill, 48f);
        match.Stores!.At(front)!.Haulers = 0;
        foreach (DefinitionId good in new[] { TestColonies.Stone, ShippedGoods.Ore, ShippedGoods.Wood })
        {
            TestCarts.Draw(match, TestColonies.HqOf(match), front, good);
        }

        match.StageGoods(front, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 4)]);
        match.StageGoods(mill, StoreRole.OutTray, [new GoodAmount(TestColonies.Planks, match.Stores.At(mill)!.OutTray!.LimitOf(match.Stores.IndexOf(TestColonies.Planks)))]);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 4)]);
        Crew(match, mill, 2);

        Standstill why = Why(match, mill)!;
        AssertChain(why, (ReasonKind.OutTrayFull, mill), (ReasonKind.EnoughThere, front));
    }

    private static Standstill? Why(Match match, EntityId building) => match.WhyStopped(match.GetBuilding(building));

    /// <summary>What the player is shown, which may be a few ticks old.</summary>
    private static Standstill? Shown(Match match, EntityId building) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(each => each.Id == building).Detail!.Standstill;

    private static void AssertChain(Standstill why, params (ReasonKind Kind, EntityId At)[] steps) => Assert.Equal(steps, why.Steps.Select(step => (step.Kind, step.At)));

    private static void GiveHelp(Match match, Standstill why)
    {
        OrderOutcome given = TestMatches.Order(match, SideId.Cyan, why.Helps[0]);
        Assert.True(given.Succeeded, $"{why.Helps[0].Kind} was refused: {given.Rejection}.");
    }

    private static EntityId CrewedMill(Match match)
    {
        EntityId mill = Beside(match, TestColonies.Sawmill, 9f);
        Crew(match, mill, 2);
        return mill;
    }

    private static EntityId Beside(Match match, DefinitionId building, float x, float z = 0f) =>
        match.AddBuilding(SideId.Cyan, building, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(x, 0f, z));

    private static void Crew(Match match, EntityId building, int count)
    {
        EntityId[] crew = [.. Enumerable.Range(0, count).Select(i => TestColonies.WorkerBeside(match, building, new Vector3(3f, 0f, i)))];
        TestOrders.For(match, MatchOrderKind.Crew, crew, building);
        Assert.True(TestMatches.RunUntil(match, () => match.WorkSpeedOf(match.GetBuilding(building)) > 0f, 20f));
        TestMatches.RunTicks(match, 2);
    }
}
