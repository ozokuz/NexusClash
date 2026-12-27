using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>A chain of events, and The Egg as the one that has everything a chain can have: what is done at one step decides the next, and it lives on in between.</summary>
public sealed class EggTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _meat = TestLongEvents.Planks;
    private static readonly DefinitionId _steel = TestColonies.Stone;

    private static MapEventRecord Card(string id, ContestRules contest, int seconds = 60) => TestLongEvents.Of(contest, seconds) with { Id = new(id), Kind = MapEventKind.Chain, StaysOpen = contest is LieInCrater };

    private static MapEventsRecord Events { get; } = TestLongEvents.With(
        [
            .. Enumerable.Range(0, 9).Select(i => TestLongEvents.Barge with { Id = new($"barge_{i}"), StaySeconds = 10 }),
            Card("crater", new LieInCrater(3, 6f, 8f, new GoodAmount(_steel, 12))),
            Card("lured", new LureChild(_meat, 4, 2)),
            Card("back", new BuyBack(new GoodAmount(_meat, 8), 20, 2)),
            Card("near", new KeepAway(6f, 1)),
            Card("thankful", new LieRoundTown(TestLongEvents.Rover, 8f, new GoodAmount(_steel, 40), 3, 2), 600) with { Opens = WeatherPhase.Omen, Ends = EventEnding.WithStorm },
            Card("owners", new VisitOwners(TestLongEvents.Rover, 8f, 2, new GoodAmount(_meat, 4), 2), 120),
            Card("home", new TakeHome(TestLongEvents.Rover, 3, new GoodAmount(_steel, 10), 2, 1)),
        ]) with
    {
        DeckSize = 8,
        Stories =
        [
            new EggStoryRules(new("egg"), new("crater"), 1, 1, TestLongEvents.Rover, TestLongEvents.Rover, new GoodAmount(_meat, 5), new EggCards(new("lured"), new("back"), new("near")),
                new EggCards(new("thankful"), new("owners"), new("home")), 5, 1, RoadReach: 1.6f, ShelterReach: 20f),
        ],
    };

    private static Match Begin() => TestLongEvents.Begin(Events, grounds: [TestLongEvents.Middle]);

    /// <summary>Lets the events before it go by until <paramref name="step"/> is called.</summary>
    private static void Reach(Match match, string step)
    {
        for (int i = 0; i < 6; i++)
        {
            TestLongEvents.Call(match);
            if (match.CurrentEvent!.Event == new DefinitionId(step))
            {
                return;
            }

            Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 200f));
        }

        Assert.Fail($"\"{step}\" never came.");
    }

    private static void Close(Match match) => Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 700f));

    private static StoryView Told(Match match) => TestMapEvents.Seen(match, null).Story!;

    private static StoryDeed LastDeed(Match match) => Told(match).Notes[^1].Deed;

    private static void HaulHome(Match match, SideId side)
    {
        Reach(match, "crater");
        Assert.Equal(OrderRejection.None, TestLongEvents.Attend(match, side, LieInCrater.Ropes, TestLongEvents.Units(match, side, 3, TestLongEvents.Middle + new Vector3(0f, 0f, 4f))));
        Assert.True(TestMatches.RunUntil(match, () => Told(match).Step == 1, 120f), "It never came home.");
        Assert.Equal(new StoryNote(new("crater"), StoryDeed.EggHauledHome, side), Assert.Single(Told(match).Notes));
        Assert.Equal(side, Told(match).Owner);
    }

    private static void Bring(Match match, SideId side, int amount)
    {
        Vector3 beside = TestLongEvents.Middle + new Vector3(side == Cyan ? -10f : 10f, 0f, 0f);
        TestLongEvents.Depot(match, side, beside, new GoodAmount(_meat, amount));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, side, _meat, TestLongEvents.Units(match, side, 2, beside + new Vector3(0f, 0f, 3f))));
    }

    private static int HeldBy(Match match, SideId side, DefinitionId good) => match.Goods.Available(side, GoodsContext.SideWide, good);

    [Fact]
    public void AStoryBeginsEarlyAndItsLaterStepsAreInNobodysDeck()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            List<DefinitionId> deck = [.. Events.Shuffled(TestColonies.ForestWorld, MatchFormat.OneVsOne, seed).Select(card => card.Id)];
            Assert.Equal(Events.DeckSize, deck.Count);
            Assert.InRange(deck.IndexOf(new("crater")), 1, 3);
            Assert.DoesNotContain(deck, card => Events.Stories[0].Later.Contains(card));
        }
    }

    [Fact]
    public void AChildThatIsFedBringsAMotherWhoKeepsTheStormOut()
    {
        Match match = Begin();
        HaulHome(match, Orange);
        TestLongEvents.Depot(match, Orange, new Vector3(38f, 0f, 12f), new GoodAmount(_meat, 200));
        Reach(match, "lured");
        int before = HeldBy(match, Orange, _meat);
        TestPeoples.EndCycle(match);
        Assert.Equal(5, before - HeldBy(match, Orange, _meat));
        Close(match);
        Assert.Equal(new StoryNote(new("lured"), StoryDeed.ChildStayed, Orange), Told(match).Notes[^1]);

        TestKeyframes.AssertPlaysOn(match, Begin, copy => TestLongEvents.Run(copy, 8f));
        Reach(match, "thankful");
        EntityId outside = TestLongEvents.Units(match, Orange, 1, new Vector3(38f, 0f, -10f))[0];
        EntityId far = TestLongEvents.Units(match, Cyan, 1, new Vector3(-10f, 0f, -30f))[0];
        Assert.True(TestMatches.RunUntil(match, () => match.Weather!.Phase == WeatherPhase.Storm, 300f));
        TestLongEvents.Run(match, 10f);
        Assert.True(match.IsSafeFromStorm(match.GetUnit(outside).Position, Orange), "The Storm came into the town.");
        Assert.False(match.IsSafeFromStorm(match.GetUnit(far).Position, Cyan));
        Close(match);
        Assert.Equal(StoryDeed.MotherThankful, LastDeed(match));
        Assert.Equal(3, match.RenownOf(Orange));
        Assert.Equal(40, TestLongEvents.OnGround(match)[_steel]);
        Assert.True(Told(match).Unit.IsNone);
    }

    [Fact]
    public void ItsMotherTakesAHungryChildFromWhoeverLuredItAway()
    {
        Match match = Begin();
        HaulHome(match, Orange);
        Reach(match, "lured");
        Bring(match, Cyan, 4);
        Close(match);
        Assert.Equal(new StoryNote(new("lured"), StoryDeed.ChildLuredAway, Cyan), Told(match).Notes[^1]);

        // Nobody has anything left for it to eat.
        TestLongEvents.Depot(match, Cyan, new Vector3(-36f, 0f, 14f));
        TestLongEvents.Depot(match, Cyan, new Vector3(-30f, 0f, -14f));
        TestPeoples.EndCycle(match);
        int stood = match.Buildings.Count(building => building.Side == Cyan);
        Reach(match, "thankful");
        Close(match);
        Assert.Equal(new StoryNote(new("thankful"), StoryDeed.MotherAngry, Cyan), Told(match).Notes[^1]);
        Assert.Equal(stood - 2, match.Buildings.Count(building => building.Side == Cyan));
        Assert.Equal(0, match.RenownOf(Cyan));
    }

    [Fact]
    public void AnEggThatWasSoldCostsEachOwnerABuildingButTheOneWhoSaysSorry()
    {
        Match match = Begin();
        TestLongEvents.Depot(match, Cyan, new Vector3(-36f, 0f, 14f));
        TestLongEvents.Depot(match, Orange, new Vector3(38f, 0f, 14f));
        Reach(match, "crater");
        EntityId[] crew = TestLongEvents.Units(match, Cyan, 3, TestLongEvents.Middle + new Vector3(0f, 0f, 4f));
        Assert.Equal(OrderRejection.NotYoursToSay, TestLongEvents.Choose(match, Cyan, LieInCrater.Sell));
        TestLongEvents.Attend(match, Cyan, LieInCrater.Ropes, crew);
        TestLongEvents.Run(match, 3f);
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, Cyan, LieInCrater.Sell));
        TestLongEvents.Run(match, 1f);
        Assert.Equal(12, TestLongEvents.OnGround(match)[_steel]);

        // It costs 8 at first and 4 later.
        Reach(match, "back");
        Bring(match, Orange, 4);
        TestLongEvents.Run(match, 12f);
        Assert.Null(Told(match).Owner);
        Close(match);
        Assert.Equal(Orange, Told(match).Owner);

        int cyan = match.Buildings.Count(building => building.Side == Cyan);
        int orange = match.Buildings.Count(building => building.Side == Orange) + 1;
        Reach(match, "owners");
        Bring(match, Orange, 4);
        Close(match);
        Assert.Equal(cyan - 1, match.Buildings.Count(building => building.Side == Cyan));
        Assert.Equal(orange, match.Buildings.Count(building => building.Side == Orange));
        Assert.Equal(StoryDeed.MotherGotEggBack, LastDeed(match));
    }

    [Fact]
    public void ItGoesBackAndEndsWellWhenItsOwnerIsOutOfTheMatch()
    {
        Match match = TestLongEvents.Begin(Events, format: MatchFormat.FreeForAllFour, grounds: [TestLongEvents.Middle]);
        HaulHome(match, Orange);
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        TestLongEvents.Run(match, 2f);
        Assert.Null(Told(match).Owner);
        Assert.Equal(StoryDeed.WentBackAlone, LastDeed(match));

        Reach(match, "near");
        TestLongEvents.Units(match, Cyan, 1, TestLongEvents.Middle + new Vector3(3f, 0f, 0f));
        TestLongEvents.Run(match, 2f);
        Assert.Equal(new StoryNote(new("near"), StoryDeed.WentNearChild, Cyan), Told(match).Notes[^1]);
        Assert.Equal(-1, match.RenownOf(Cyan));

        Reach(match, "home");
        EntityId bold = TestLongEvents.Units(match, Cyan, 1, TestLongEvents.Middle + new Vector3(3f, 0f, 6f))[0];
        EntityId other = TestLongEvents.Units(match, SideId.Magenta, 1, TestLongEvents.Middle + new Vector3(0f, 0f, 6f))[0];
        TestLongEvents.Run(match, 5f);
        Assert.Equal(1, match.RenownOf(SideId.Magenta));
        Assert.Equal(OrderRejection.NothingLeftThere, TestMatches.Order(match, Cyan, MatchOrder.FetchFromEvent(Cyan, [bold], TestLongEvents.IdOf(match), 0)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Magenta, MatchOrder.FetchFromEvent(SideId.Magenta, [other], TestLongEvents.IdOf(match), 0)).Rejection);
        Close(match);
        Assert.Equal(3, Told(match).Step);
    }

    /// <summary>Its time is up while it is on its way, so it goes on; then nobody pulls it any more, or there is nothing left to pull.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEggThatNobodyHaulsAnyMoreAfterItsTimeHatchesWhereItLies(bool isBroken)
    {
        Match match = Begin();
        Reach(match, "crater");
        EntityId[] crew = TestLongEvents.Units(match, Orange, 3, TestLongEvents.Middle + new Vector3(0f, 0f, 4f));
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent!.CloseAt - match.Tick < 4 * TickRate.TicksPerSecond, 120f));
        TestLongEvents.Attend(match, Orange, LieInCrater.Ropes, crew);
        Close(match);
        Assert.NotNull(match.LeftOpenEvent);
        Assert.Empty(Told(match).Notes);

        if (isBroken)
        {
            TestDamage.Destroy(match, Told(match).Unit, by: Cyan);
        }
        else
        {
            TestMatches.Order(match, Orange, MatchOrder.GroupMove(MatchOrderKind.Move, Orange, crew, new Vector3(30f, 0f, 20f), 1f, 0f));
        }

        TestLongEvents.Run(match, 2f);
        Assert.Null(match.LeftOpenEvent);
        Assert.Equal(new StoryNote(new("crater"), StoryDeed.EggLeftAlone, null), Assert.Single(Told(match).Notes));
        Reach(match, "near");
    }

    /// <summary>The HQ of its owner falls at the end of the very tick before the one in which a rival puts food down.</summary>
    [Fact]
    public void FoodForAChildWhoseOwnerIsJustOutIsNotTaken()
    {
        Match timed = Fed();
        Assert.True(TestMatches.RunUntil(timed, () => timed.CurrentEvent!.Contest!.Result(timed).Standings.Count > 0, 60f), "Nobody brought any.");

        Match match = Fed();
        EntityId home = match.Buildings.First(building => building.Side == Orange).Id;
        while (match.Tick < timed.Tick - 2)
        {
            match.Step();
        }

        TestDamage.QueueDestroy(match, home, by: Cyan);
        match.Step();
        Assert.True(match.IsDefeated(Orange));
        TestLongEvents.Run(match, 20f);
        Assert.Null(Told(match).Owner);
        Assert.Null(match.FindGoodsError());

        static Match Fed()
        {
            Match match = TestLongEvents.Begin(Events, format: MatchFormat.FreeForAllFour, grounds: [TestLongEvents.Middle]);
            match.StageStory(new("lured"), Orange, TestLongEvents.Middle);
            Reach(match, "lured");
            Vector3 beside = TestLongEvents.Middle + new Vector3(-10f, 0f, 0f);
            TestLongEvents.Depot(match, Cyan, beside, new GoodAmount(_meat, 4));
            TestLongEvents.Deliver(match, Cyan, _meat, TestLongEvents.Units(match, Cyan, 1, beside + new Vector3(0f, 0f, 3f)));
            return match;
        }
    }

    [Fact]
    public void AMotherWhoseWayWasForNothingComesOnlyOnce()
    {
        Match match = TestLongEvents.Begin(Events, format: MatchFormat.FreeForAllFour, grounds: [TestLongEvents.Middle]);
        match.StageStory(new("thankful"), Orange, TestLongEvents.Middle);
        Reach(match, "thankful");
        TestMatches.Order(match, Orange, MatchOrder.Surrender(Orange));
        TestLongEvents.Run(match, 2f);
        Assert.Equal(StoryDeed.MotherTookChildHome, LastDeed(match));
        Assert.Equal(3, Told(match).Step);
    }
}
