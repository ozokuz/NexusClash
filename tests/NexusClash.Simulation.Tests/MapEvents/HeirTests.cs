using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Heir;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Heir, Probably: who stands by them decides what they become, and only the envoys tell everybody whether they were real.</summary>
public sealed class HeirTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _clothes = TestLongEvents.Planks;
    private static readonly DefinitionId _steel = TestColonies.Stone;
    private static readonly DefinitionId _food = TestCarts.Wood;
    private static readonly EnvoyParty _party = new(TestLongEvents.Rover, 2, 6f);

    private static MapEventRecord Card(string id, ContestRules contest, int seconds = 60) => TestLongEvents.Of(contest, seconds) with { Id = new(id), Kind = MapEventKind.Chain };

    private static MapEventsRecord Events { get; } = TestLongEvents.With(
        [
            .. Enumerable.Range(0, 9).Select(i => TestLongEvents.Barge with { Id = new($"barge_{i}"), StaySeconds = 10 }),
            Card("asks", new AskSupport(new GoodAmount(_clothes, 5), new GoodAmount(_steel, 5), 5, TestLongEvents.Rover, 5, 12f), 90),
            Card("crowned", new CrownHeir(1)),
            Card("guest", new VisitHost(6f), 120),
            Card("shop", new SellTitles(new GoodAmount(_clothes, 2), 3)),
            Card("judged", new JudgeRuler(_party, 2, 2), 120),
            Card("rewarded", new RewardHost(_party, 3, new GoodAmount(_clothes, 7)), 120),
            Card("insulted", new InsultEnvoys(_party, 1), 120),
        ]) with
    {
        DeckSize = 8,
        Stories =
        [
            new HeirStoryRules(new("heir"), new("asks"), 1, 1, TestLongEvents.Rover, TestLongEvents.Rover, new HeirCards(new("crowned"), new("guest"), new("shop")), new HeirCards(new("judged"), new("rewarded"), new("insulted")), 20,
                [_food], 10, 1),
        ],
    };

    /// <summary>A match in which the Heir is what <paramref name="isReal"/> says: whether they are lies in the Event seed.</summary>
    private static Match Begin(bool isReal, MatchFormat format = MatchFormat.OneVsOne) =>
        TestLongEvents.Begin(Events, format: format, eventSeed: Enumerable.Range(1, 60).First(seed => MatchRandom.ForMapEvent(seed, -1).Next(0, 2) == 0 == isReal), grounds: [TestLongEvents.Middle]);

    private static void Reach(Match match, string step)
    {
        for (int i = 0; i < 6; i++)
        {
            TestLongEvents.Call(match);
            if (match.CurrentEvent!.Event == new DefinitionId(step))
            {
                return;
            }

            Close(match);
        }

        Assert.Fail($"\"{step}\" never came.");
    }

    private static void Close(Match match) => Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 200f));

    private static StoryView Told(Match match, SideId? viewer = null) => TestMapEvents.Seen(match, viewer).Story!;

    private static bool Was(Match match, StoryDeed deed, SideId? by = null) => Told(match).Notes.Any(note => note.Deed == deed && note.By == by);

    private static void Support(Match match, SideId side)
    {
        Vector3 beside = TestLongEvents.Middle + new Vector3(side == Cyan ? -10f : 10f, 0f, 8f);
        TestLongEvents.Depot(match, side, beside, new GoodAmount(_clothes, 5), new GoodAmount(_steel, 5));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, _clothes, TestLongEvents.Units(match, side, 2, beside + new Vector3(0f, 0f, 3f))));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, _steel, TestLongEvents.Units(match, side, 2, beside + new Vector3(2f, 0f, 3f))));
        Assert.True(TestMatches.RunUntil(match, () => Was(match, StoryDeed.HeirSupported, side), 60f), "They never got it all.");
    }

    private static int HeldBy(Match match, SideId side, DefinitionId good) => match.Goods.Available(side, GoodsContext.SideWide, good);

    /// <summary>A Cart line of <paramref name="side"/> beside everything else, and what it brings until <paramref name="crates"/> were taken from it. Returns where it begins.</summary>
    private static EntityId DriveUntilTaxed(Match match, SideId side, float z, int crates)
    {
        EntityId from = TestLongEvents.Depot(match, side, new Vector3(-20f, 0f, z), new GoodAmount(TestCarts.Ore, 60));
        EntityId to = TestLongEvents.Depot(match, side, new Vector3(8f, 0f, z));
        match.StageRoad(RoadKind.Dirt, TestRoads.CellOf(match, new Vector3(-17.5f, 0f, z + 0.5f)), TestRoads.CellOf(match, new Vector3(5.5f, 0f, z + 0.5f)));
        TestLongEvents.Units(match, side, 2, new Vector3(-16f, 0f, z + 6f));
        match.AddCart(side, from);
        match.AddCart(side, from);
        TestCarts.Draw(match, from, to, TestCarts.Ore, carts: 2, side: side);
        Assert.True(TestMatches.RunUntil(match, () => TaxPaidBy(match, side) >= crates, 200f), $"Nothing was taken. {string.Join(' ', match.Fleet!.Carts.Select(TestCarts.Describe))} Brought {TestCarts.HeldAt(match, to, TestCarts.Ore)}.");
        Assert.Null(match.FindGoodsError());
        return from;
    }

    private static int TaxPaidBy(Match match, SideId side) => Told(match).Sides[(int)side].TaxPaid;

    [Fact]
    public void OnlyTheSideThatLookedKnowsWhatAClueSaysAndTwoThatAgreeAreRight()
    {
        Match match = Begin(isReal: true);
        Reach(match, "asks");
        for (int clue = AskSupportContest.FirstClue; clue < AskSupportContest.FirstClue + 3; clue++)
        {
            Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, Cyan, clue, TestLongEvents.Units(match, Cyan, 1, TestLongEvents.Seen<FieldView>(match, null).Parts[clue].Place)));
        }

        TestLongEvents.Run(match, 3f);
        Assert.All(Clues(match, Cyan), clue => Assert.Equal(AskSupportContest.Unread, clue.State));
        TestLongEvents.Run(match, 4f);
        Assert.Equal([AskSupportContest.SaysReal, AskSupportContest.SaysReal, AskSupportContest.SaysFraud], Clues(match, Cyan).Select(clue => clue.State).Order());
        Assert.All(new SideId?[] { Orange, null }.SelectMany(viewer => Clues(match, viewer)), clue => Assert.Equal((AskSupportContest.Unread, 0), (clue.State, clue.Count)));
        TestKeyframes.AssertPlaysOn(match, () => Begin(isReal: true), copy => TestLongEvents.Run(copy, 5f));

        Close(match);
        Assert.All(Assert.IsType<FieldView>(match.LastEvent!.Contest).Parts, part => Assert.Equal(0, part.State));
        Assert.DoesNotContain(Told(match).Notes, note => note.Deed is StoryDeed.HeirWasReal or StoryDeed.HeirWasFraud);
    }

    private static IEnumerable<FieldPart> Clues(Match match, SideId? viewer) => TestLongEvents.Seen<FieldView>(match, viewer).Parts.Skip(AskSupportContest.FirstClue);

    [Fact]
    public void ARealRulerTaxesEveryRoadForGood()
    {
        Match match = Begin(isReal: true);
        Reach(match, "asks");
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, Orange, AskSupportContest.Fraud));
        Assert.Equal(OrderRejection.EventHasEnough, TestLongEvents.Deliver(match, Orange, _steel, TestLongEvents.Units(match, Orange, 1, TestLongEvents.HomeOf(Orange) + new Vector3(0f, 0f, 8f))));
        Support(match, Cyan);
        Close(match);
        Reach(match, "crowned");
        Assert.Equal(1, match.RenownOf(Cyan));
        Assert.Equal(1, Told(match).Sides[(int)Cyan].Titles);
        Assert.Equal(0, match.RenownOf(Orange));

        int before = HeldBy(match, Cyan, TestCarts.Ore);
        EntityId source = DriveUntilTaxed(match, Orange, -24f, 2);
        Assert.Equal(before + TaxPaidBy(match, Orange), HeldBy(match, Cyan, TestCarts.Ore));
        Reach(match, "judged");
        Close(match);
        Assert.True(Was(match, StoryDeed.HeirWasReal));
        Assert.Equal(3, match.RenownOf(Cyan));
        int paid = TaxPaidBy(match, Orange);
        match.StageGoods(source, StoreRole.Depot, [new GoodAmount(TestCarts.Ore, 100)]);
        Assert.True(TestMatches.RunUntil(match, () => TaxPaidBy(match, Orange) > paid, 300f), $"The taxes ended. {string.Join(' ', match.Fleet!.Carts.Select(TestCarts.Describe))}");
    }

    [Fact]
    public void AFalseRulerCostsWhoCrownedThemTwiceWhatTheyGot()
    {
        Match match = Begin(isReal: false);
        Reach(match, "asks");
        Support(match, Cyan);
        TestLongEvents.Choose(match, Orange, AskSupportContest.Fraud);
        Reach(match, "crowned");
        TestLongEvents.Depot(match, Cyan, new Vector3(-36f, 0f, 14f), new GoodAmount(TestCarts.Ore, 50));
        int before = HeldBy(match, Cyan, TestCarts.Ore);
        DriveUntilTaxed(match, Orange, -24f, 2);
        Reach(match, "judged");
        Assert.True(TestMatches.RunUntil(match, () => Told(match).Notes[^1].Deed == StoryDeed.HeirWasFraud, 120f));
        int paid = TaxPaidBy(match, Orange);
        Assert.Equal(before - paid, HeldBy(match, Cyan, TestCarts.Ore));
        Assert.Equal(1, match.RenownOf(Cyan));
        TestLongEvents.Run(match, 60f);
        Assert.Equal(paid, TaxPaidBy(match, Orange));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AGuestEatsForTenAndTellsTheirHostTheNextCard(bool isReal)
    {
        Match match = Begin(isReal, MatchFormat.FreeForAllFour);
        Reach(match, "asks");
        Support(match, Orange);
        TestLongEvents.Depot(match, Orange, new Vector3(38f, 0f, 14f), new GoodAmount(_food, 25), new GoodAmount(_clothes, 20));
        Reach(match, "guest");
        Assert.True(TestMatches.RunUntil(match, () => Was(match, StoryDeed.HeirMovedIn, Orange), 120f), "They never arrived.");
        TestLongEvents.Run(match, 1f);
        DefinitionId? next = Told(match, Orange).Foreseen;
        Assert.NotNull(next);
        Assert.Null(Told(match, Cyan).Foreseen);
        Assert.Null(Told(match).Foreseen);
        TestLongEvents.Call(match);
        Close(match);
        TestLongEvents.Call(match);
        Assert.Equal(next, match.CurrentEvent!.Event);
        Assert.Equal(new DefinitionId("rewarded"), next);
        int food = HeldBy(match, Orange, _food);
        TestPeoples.EndCycle(match);
        Assert.Equal(food - 10, HeldBy(match, Orange, _food));

        int planks = HeldBy(match, Orange, _clothes);
        int laid = TestLongEvents.OnGround(match)[_steel];
        Close(match);
        Assert.Equal(isReal ? 3 : 0, match.RenownOf(Orange));
        Assert.Equal(isReal ? 0 : 7, planks - HeldBy(match, Orange, _clothes));
        Assert.Equal(isReal ? 5 : 0, TestLongEvents.OnGround(match)[_steel] - laid);
        Assert.True(Told(match).Unit.IsNone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutSupportTheySellTitlesUntilTheEnvoysCome(bool isReal)
    {
        Match match = Begin(isReal);
        Reach(match, "asks");
        Close(match);
        Assert.True(Was(match, StoryDeed.NobodySupportedHeir));
        Reach(match, "shop");
        Vector3 beside = TestLongEvents.Middle + new Vector3(-10f, 0f, 0f);
        TestLongEvents.Depot(match, Cyan, beside, new GoodAmount(_clothes, 20));
        int mood = MoodOf(match);
        TestLongEvents.Deliver(match, Cyan, _clothes, TestLongEvents.Units(match, Cyan, 2, beside + new Vector3(0f, 0f, 3f)));
        TestLongEvents.Run(match, 50f);
        Assert.Equal(3, Told(match).Sides[(int)Cyan].Titles);
        Assert.Equal(mood + 1, MoodOf(match));

        Reach(match, "insulted");
        Close(match);
        Assert.Equal(!isReal, Told(match).HasCrowns);
        TestLongEvents.Run(match, 5f);
        Assert.Equal(isReal, match.CurrentEvent == null);
        TestPeoples.EndCycle(match);
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent != null, 700f), "Nobody ever came again.");
    }

    /// <summary>A Cart takes what lies there, and three Planks are one title and a half.</summary>
    [Fact]
    public void CartsBringTheShopWholePricesOnly()
    {
        Match match = Begin(isReal: true);
        match.StageStory(new("shop"), Orange, TestLongEvents.Middle);
        Reach(match, "shop");
        EntityId depot = TestLongEvents.Depot(match, Cyan, new Vector3(-16f, 0f, 4f), new GoodAmount(_clothes, 3));
        TestColonies.Empty(match, match.Buildings.Single(building => building.Side == Cyan && building.Id != depot).Id);
        match.StageRoad(RoadKind.Dirt, TestRoads.CellOf(match, new Vector3(-13.5f, 0f, 4.5f)), TestRoads.CellOf(match, new Vector3(1.5f, 0f, 4.5f)));
        match.AddCart(Cyan, depot);
        TestColonies.WorkerBeside(match, depot, new Vector3(0f, 0f, 3f));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CartsToEvent(Cyan, TestLongEvents.IdOf(match), _clothes, 1)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => Told(match).Sides[(int)Cyan].Titles > 0, 50f), "It brought nothing.");
        TestLongEvents.Run(match, 5f);
        Assert.Equal((1, 1), (Told(match).Sides[(int)Cyan].Titles, HeldBy(match, Cyan, _clothes)));
    }

    private static int MoodOf(Match match) => match.MoodCausesOf(Cyan).Count(cause => cause.Kind == MoodCauseKind.Title);

    [Fact]
    public void TheyOpenAShopWhenWhoeverStoodByThemIsOutOfTheMatch()
    {
        Match match = Begin(isReal: false, MatchFormat.FreeForAllFour);
        Reach(match, "asks");
        Support(match, Orange);
        Close(match);
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        TestLongEvents.Run(match, 2f);
        Assert.True(Was(match, StoryDeed.HeirOnTheirOwn));
        Reach(match, "shop");
        Reach(match, "insulted");
        Close(match);
        Assert.Equal(3, Told(match).Step);
    }

    /// <summary>The envoys are on their way when whoever stood by the Heir goes: they say what they came to say, and nobody comes a second time.</summary>
    [Theory]
    [InlineData("judged")]
    [InlineData("rewarded")]
    public void TheEnvoysComeOnlyOnceWhenTheLastSupporterLeavesWhileTheyWalk(string last)
    {
        Match match = Begin(isReal: false, MatchFormat.FreeForAllFour);
        match.StageStory(new(last), Orange, TestLongEvents.Middle);
        Reach(match, last);
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        Close(match);
        Assert.True(Was(match, StoryDeed.HeirWasFraud));
        Assert.Equal(3, Told(match).Step);
    }
}
