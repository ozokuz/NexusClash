using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>Map events from Rumour to Close: when they come, who hears of them when, and what the Long Barge's kind of contest pays.</summary>
public sealed class MapEventTests
{
    private const int RumourAt = TestMapEvents.FirstCall - TestMapEvents.Rumour;
    private static readonly SideId[] _duel = [SideId.Cyan, SideId.Orange];

    [Fact]
    public void AnEventIsRumouredThenCalledThenClosedForEverybody()
    {
        Match match = TestMapEvents.OnFlatGround();
        foreach (SideId? viewer in (SideId?[])[SideId.Cyan, SideId.Orange, null])
        {
            Assert.Equal([TestMapEvents.Barge.Id], TestMapEvents.Seen(match, viewer).Deck);
            Assert.Single(TestMapEvents.Seen(match, viewer).Grounds);
        }

        // Neither a Side nor a Spectator is told that one is planned.
        TestMapEvents.RunTo(match, RumourAt - 1);
        Assert.All((SideId?[])[SideId.Cyan, SideId.Orange, null], viewer => Assert.Null(TestMapEvents.Seen(match, viewer).Current));
        TestMapEvents.RunTo(match, RumourAt + 1);
        MapEventView rumour = TestMapEvents.Seen(match, SideId.Orange).Current!;
        Assert.Equal((TestMapEvents.Barge.Id, false), (rumour.Event, rumour.IsOpen));
        Assert.Equal(TestMapEvents.Rumour - 1, rumour.SecondsLeft, 0.1f);
        EntityId[] worker = TestMapEvents.Workers(match, SideId.Cyan, 1);
        Assert.Equal(OrderRejection.EventNotOpen, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, worker));

        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Assert.Equal([ShippedGoods.Ore, ShippedGoods.Wood], TestMapEvents.Holds(match).Holds.Select(hold => hold.Good).OrderBy(good => good.Value));

        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 1);
        MapEventsView after = TestMapEvents.Seen(match, SideId.Orange);
        Assert.Null(after.Current);
        Assert.Equal([TestMapEvents.Barge.Id], after.Played);
        Assert.Empty(after.Last!.Sides);
    }

    /// <summary>The bytes sent before the Rumour are the same whatever comes, and the deck gives no order away.</summary>
    [Fact]
    public void WhatASideIsSentBeforeTheRumourDoesNotDependOnTheEventSeed()
    {
        Match[] matches = [.. Enumerable.Range(1, 6).Select(seed => TestMapEvents.OnFlatGround(TestMapEvents.Several(5), eventSeed: seed))];
        Assert.True(matches.Select(match => match.EventDeck[0].Id).Distinct().Count() > 1);
        for (int second = 1; second < RumourAt; second++)
        {
            byte[][] sent = [.. matches.Select(match =>
            {
                TestMapEvents.RunTo(match, second);
                return MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Orange)), []);
            })];
            Assert.All(sent, each => Assert.Equal(sent[0], each));
        }

        Assert.All(matches, match => Assert.Null(TestMapEvents.Seen(match, null).EventSeed));
    }

    /// <summary>8 of Cyan, then 4 of Orange: the last four are worth as much as sixteen, and the hold that isn't full pays its price.</summary>
    [Fact]
    public void AFullHoldPaysMoreForWhatCameLateAndOneThatIsNotFullPaysThePlainPrice()
    {
        Match match = TestMapEvents.OnFlatGround();
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 2);
        EntityId[] orange = TestMapEvents.Workers(match, SideId.Orange, 2);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Credits[] before = [.. _duel.Select(side => TestLand.CreditsOf(match, side))];
        Assert.Equal(OrderRejection.NotWantedThere, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Crystal, cyan));
        Assert.Equal(OrderRejection.None, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan));
        Assert.True(TestMatches.RunUntil(match, () => HoldOf(match, ShippedGoods.Wood).Count == 8, 20f));
        TestMatches.Order(match, SideId.Cyan, SendAway(SideId.Cyan, cyan));
        Assert.Equal(32, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.None, TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, orange[0]));
        Assert.Equal(OrderRejection.None, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Ore, cyan[0]));
        Assert.True(TestMatches.RunUntil(match, () => HoldOf(match, ShippedGoods.Wood).Count == 12 && HoldOf(match, ShippedGoods.Ore).Count >= 4, 20f));
        TestMatches.Order(match, SideId.Cyan, SendAway(SideId.Cyan, cyan));
        Assert.Equal(OrderRejection.EventHasEnough, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan[1]));
        Assert.Equal(before, _duel.Select(side => TestLand.CreditsOf(match, side)));
        int ore = HoldOf(match, ShippedGoods.Ore).Count;

        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 1);

        var cyanPaid = Credits.Of((4 * 10) + (4 * 20) + (ore * 12));
        var orangePaid = Credits.Of(4 * 40);
        Assert.Equal([before[0] + cyanPaid, before[1] + orangePaid], _duel.Select(side => TestLand.CreditsOf(match, side)));
        Assert.Equal(
            [new MapEventShare(SideId.Cyan, 8 + ore, 1, cyanPaid), new MapEventShare(SideId.Orange, 4, 2, orangePaid)],
            TestMapEvents.Seen(match, SideId.Orange).Last!.Sides);
        Assert.Equal((40 - 8, 40 - ore), (match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore)));
    }

    /// <summary>What is on somebody's back when it gets another Order, or when the event closes, is back in the Stockpile.</summary>
    [Fact]
    public void NoGoodsAreLostOnTheWay()
    {
        Match match = TestMapEvents.OnFlatGround();
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 3);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan);
        Assert.True(TestMatches.RunUntil(match, () => cyan.All(unit => match.DeliveryOf(unit)?.Load > 0), 10f));
        Assert.Equal(40 - (3 * TestMapEvents.PerTrip), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, cyan[0]));
        TestMatches.Order(match, SideId.Cyan, SendAway(SideId.Cyan, [cyan[1]]));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(40 - TestMapEvents.PerTrip, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));

        // The hold fills up while the last ones carry more than it takes.
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, [cyan[1], .. TestMapEvents.Workers(match, SideId.Orange, 0)]);
        Assert.True(TestMatches.RunUntil(match, () => HoldOf(match, ShippedGoods.Wood).Count == TestMapEvents.Room, 30f));
        TestMatches.RunTicks(match, 2);
        Assert.Equal((null, null), (match.DeliveryOf(cyan[1]), match.DeliveryOf(cyan[2])));
        Assert.Equal(40 - TestMapEvents.Room, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
    }

    /// <summary>Or a Medal would pay for buying, carrying a few steps and selling in a circle.</summary>
    [Fact]
    public void WhatWasBoughtAndComesBackIsStillBought()
    {
        Match match = TestMapEvents.OnFlatGround();
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 1);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Wood, TestMapEvents.PerTrip, SideId.Cyan));
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan);
        Assert.True(TestMatches.RunUntil(match, () => match.DeliveryOf(cyan[0])?.Load > 0, 10f));
        TestMatches.RunTicks(match, 2);
        TestMatches.Order(match, SideId.Cyan, SendAway(SideId.Cyan, cyan));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(TestMapEvents.PerTrip, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(TestMapEvents.PerTrip, match.BoughtOf(SideId.Cyan, ShippedGoods.Wood));
    }

    /// <summary>Maren makes a Guard of it for a while: its load is back in the Stockpile meanwhile, and afterwards it brings more.</summary>
    [Fact]
    public void AWorkerThatIsCalledAwayGoesOnDeliveringAfterwards()
    {
        (Match match, EntityId worker, EntityId hero) = WithMaren(TestMapEvents.Events);
        DefinitionId good = TestMapEvents.Holds(match).Holds[0].Good;
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(good, 40)]);
        Assert.Equal(OrderRejection.None, TestMapEvents.Deliver(match, SideId.Cyan, good, worker));
        Assert.True(TestMatches.RunUntil(match, () => match.DeliveryOf(worker)?.Load > 0, 10f));

        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat);
        Assert.Null(match.DeliveryOf(worker));
        Assert.Equal(40, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, good));

        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<TemporaryJob>(ShippedHeroes.Maren).Seconds + 0.2f);
        Assert.Equal(good, match.DeliveryOf(worker)?.Good);
    }

    [Fact]
    public void AWorkerThatIsCalledAwayGoesBackToWhatItFetchedOrWhereItStood()
    {
        CrateRow row = new(12, 12, Amount: 3);
        MapEventRecord fire = TestMapEvents.Barge with { StaySeconds = 200, Contest = new EmptyRows([row, row], CratesPerRow: 9, RowSeconds: 90, [], BucketAmount: 5, BucketSeconds: 9), Rewards = [], Unanswered = [] };
        (Match match, EntityId worker, EntityId hero) = WithMaren(TestMapEvents.With(fire));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.FetchFromEvent(SideId.Cyan, [worker], TestMapEvents.Seen(match, null).Current!.Id, 1));
        CallAway(match, hero, () => match.IsAtMapEvent(worker));
        Assert.Equal(1, match.FetchOf(worker)?.Spot);

        MapEventRecord crates = ShippedDefinitions.Create().ModeOrDefault(new("short_economy")).Events!.Get(new("locked_crate")) with { RumourSeconds = TestMapEvents.Rumour };
        (match, worker, hero) = WithMaren(TestMapEvents.With(crates));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.AttendEvent(SideId.Cyan, [worker], TestMapEvents.Seen(match, null).Current!.Id, 0));
        CallAway(match, hero, () => match.IsAtMapEvent(worker));
        Assert.Equal(0, match.PostOf(worker)?.Spot);
    }

    private static void CallAway(Match match, EntityId hero, System.Func<bool> isAtEvent)
    {
        Assert.True(isAtEvent());
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat);
        Assert.False(isAtEvent());
        TestHeroes.RunSeconds(match, ShippedDefinitions.Effect<TemporaryJob>(ShippedHeroes.Maren).Seconds + 0.2f);
    }

    /// <summary>A match with an open event, in which Cyan has a Worker and Maren, who can make a Guard of it for a while.</summary>
    private static (Match Match, EntityId Worker, EntityId Hero) WithMaren(MapEventsRecord events)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        shipped = shipped.With(modes: [shipped.ModeOrDefault(new("short_economy")) with { Events = events, IsCombatOff = false }]);
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = new("short_economy"), MapSize = new(64f, 64f), Factions = [ShippedElarans.Id, ShippedElarans.Id], EventSeed = 5 },
            shipped,
            TestMaps.FlatPathfinder(64, 64));
        match.AddEventGround(Vector3.Zero, 4);
        match.AddBuilding(SideId.Cyan, ShippedElarans.Hq, new Vector3(14f, 0f, 0f));
        match.AddBuilding(SideId.Orange, ShippedElarans.Hq, new Vector3(-24f, 0f, 0f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, new Vector3(7f, 0f, 5f));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Maren, new Vector3(7f, 0f, 7f));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return (match, worker, hero);
    }

    /// <summary>What it brings still counts for its Worth, or it would be cheaper to buy meanwhile. Then its Workers drop what they are at, so no load goes missing, and what it brought before pays into the one purse there is now.</summary>
    [Fact]
    public void WhatASideBroughtBeforeItWasBoughtOutPaysItsBuyer()
    {
        Match match = TestMapEvents.OnFlatGround(format: MatchFormat.FreeForAllThree, edit: economy => economy with
        {
            Buyouts = TestBuyouts.Buyouts,
            Shares = TestBuyouts.Economy.Shares,
            Worth = TestBuyouts.Economy.Worth,
            Debt = TestBuyouts.Economy.Debt,
        });
        EntityId[] orange = TestMapEvents.Workers(match, SideId.Orange, 2);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 5);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        WorthBreakdown? worth = match.WorthOf(SideId.Orange);
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, orange);
        Assert.True(TestMatches.RunUntil(match, () => HoldOf(match, ShippedGoods.Wood).Count > 0, 20f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Equal(worth, match.WorthOf(SideId.Orange));
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Orange, 6);
        Assert.True(TestMatches.RunUntil(match, () => match.IsBranch(SideId.Orange), TestBuyouts.FinalCallSeconds + 1));
        Assert.All(orange, unit => Assert.Null(match.DeliveryOf(unit)));
        int brought = HoldOf(match, ShippedGoods.Wood).Count;
        Assert.True(brought > 0);
        Assert.Equal(40 - brought, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood));
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);

        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, TestMapEvents.Stay));
        MapEventShare share = Assert.Single(match.LastEvent!.Sides);
        Assert.Equal((SideId.Orange, brought), (share.Side, share.Score));
        Assert.Equal(before + share.Paid, TestLand.CreditsOf(match, SideId.Cyan));
    }

    [Fact]
    public void WhatNobodyBroughtCostsMoreForAWhile()
    {
        Match match = TestMapEvents.OnFlatGround();
        Credits before = match.Market!.PriceOf(ShippedGoods.Wood);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 2);
        Assert.True(match.Market.PriceOf(ShippedGoods.Wood) > before);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 18);
        Assert.Equal(before, match.Market.PriceOf(ShippedGoods.Wood));
    }

    [Fact]
    public void TheWinnerHearsOfTheNextEventLast()
    {
        Match match = TestMapEvents.OnFlatGround(TestMapEvents.Several(2), MatchFormat.TwoVsTwo);
        SideId partner = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != SideId.Cyan && match.TeamOf(side) == match.TeamOf(SideId.Cyan));
        SideId[] rivals = [.. MatchFormats.Sides(MatchFormat.TwoVsTwo).Where(side => match.TeamOf(side) != match.TeamOf(SideId.Cyan))];
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 1);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan);
        TestMapEvents.RunTo(match, RumourAt + TestMapEvents.Every + 1);

        Assert.All((SideId[])[SideId.Cyan, partner], side => Assert.Null(TestMapEvents.Seen(match, side).Current));
        Assert.All(rivals, side => Assert.NotNull(TestMapEvents.Seen(match, side).Current));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Every + 1);
        Assert.True(TestMapEvents.Seen(match, partner).Current!.IsOpen);
        Assert.NotEqual(TestMapEvents.Seen(match, partner).Played[0], TestMapEvents.Seen(match, partner).Current!.Event);
    }

    /// <summary>Whatever else is announced, no Rumour, Call or Close falls together with it, and the last event is over in time.</summary>
    [Fact]
    public void EventsKeepAwayFromOtherNewsAndFromTheClosingBell()
    {
        const int bell = 400;
        EventTimesRecord traders = TestDeals.Traders.Times with { FirstAtSeconds = TestMapEvents.FirstCall, EverySeconds = 45 };
        MapEventsRecord events = TestMapEvents.Several(12) with { ClearBeforeBellSeconds = 30 };
        Match match = TestMapEvents.OnFlatGround(events, edit: economy => economy with
        {
            Traders = TestDeals.Traders with { Times = traders },
            Buyouts = TestBuyouts.Economy.Buyouts! with { ClosingBellSeconds = bell, BellNoticeSeconds = 60 },
            Shares = TestBuyouts.Economy.Shares,
            Worth = TestBuyouts.Economy.Worth,
            Debt = TestBuyouts.Economy.Debt,
        });
        match.AddLanding(new Vector3(-20f, 0f, -20f));
        List<long> news = [];
        bool wasThere = false;
        bool wasOpen = false;
        while (match.Tick < (bell - 1) * TickRate.TicksPerSecond)
        {
            MapEventView? current = TestMapEvents.Seen(match, null).Current;
            if ((current != null, current?.IsOpen == true) != (wasThere, wasOpen))
            {
                news.Add(match.Tick);
            }

            (wasThere, wasOpen) = (current != null, current?.IsOpen == true);
            TestMatches.RunTicks(match, 1);
        }

        Assert.True(news.Count >= 9, $"Only {news.Count} pieces of news.");
        long[] loud = [.. Enumerable.Range(0, 9).SelectMany(round => new[] { traders.AnnouncedAt(round), traders.ComesAt(round) }), (bell - 60) * TickRate.TicksPerSecond];
        Assert.All(news, tick => Assert.All(loud, other => Assert.True(System.Math.Abs(tick - other) >= (events.QuietSeconds * TickRate.TicksPerSecond) - 1, $"News at {tick} beside {other}.")));
        Assert.True(news[^1] <= ((bell - 30) * TickRate.TicksPerSecond) + 1);
        Assert.False(wasThere);
    }

    [Fact]
    public void AMatchGoesOnTheSameFromAKeyframeInTheMiddleOfAnEvent()
    {
        Match match = TestMapEvents.OnFlatGround(TestMapEvents.Several(3));
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 2);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan);
        Assert.True(TestMatches.RunUntil(match, () => HoldOf(match, ShippedGoods.Wood).Count > 0, 20f));

        TestKeyframes.AssertPlaysOn(match, () => TestMapEvents.OnFlatGround(TestMapEvents.Several(3)), each => TestMatches.RunTicks(each, TestMapEvents.Every * TickRate.TicksPerSecond));
    }

    [Fact]
    public void EventsThatAreOffLeaveTheMatchAsItWas()
    {
        MatchModeRecord mode = TestEconomy.Mode with { Events = TestMapEvents.Events };
        Assert.Null(new EconomySettings { Events = new MapEventSettings { Pace = EventPace.Off } }.Apply(mode).Events);

        var small = (PayPerCrate)new MapEventSettings { Prizes = EventPrizes.Small }.Apply(mode).Events!.Catalogue[0].Rewards[0];
        Assert.Equal([1000, 1500, 2500], small.Steps.Select(step => step.PerMille));
    }

    [Fact]
    public void AKindThatIsLeftOutTakesItsStoriesAndThePlacesOfItsEventsAlong()
    {
        MatchModeRecord mode = ShippedDefinitions.Create().ModeOrDefault(TestColonies.Mode);
        MapEventsRecord Kept(params MapEventKind[] kinds) => kinds.Aggregate(new MapEventSettings(), (settings, kind) => settings.WithKind(kind, comes: false)).Apply(mode).Events!;

        MapEventRecord ofItsOwn = mode.Events!.Catalogue.First(each => each.Use != null);
        MapEventsRecord withoutIt = Kept(ofItsOwn.Kind);
        Assert.DoesNotContain(withoutIt.Catalogue, each => each.Kind == ofItsOwn.Kind);
        Assert.DoesNotContain(withoutIt.Grounds, ground => ground.Use == ofItsOwn.Use);
        Assert.Equal(mode.Events.Stories, withoutIt.Stories);

        MapEventsRecord withoutStories = Kept(MapEventKind.Chain);
        Assert.Empty(withoutStories.Stories);
        Assert.DoesNotContain(withoutStories.Catalogue, each => mode.Events.Stories.Any(story => story.First == each.Id || story.Later.Contains(each.Id)));
        Assert.Equal(mode.Events.Grounds, withoutStories.Grounds);
    }

    private static MatchOrder SendAway(SideId side, EntityId[] units) => MatchOrder.GroupMove(MatchOrderKind.Move, side, units, new Vector3(20f, 0f, 0f), -1f, 0.5f);

    private static HoldView HoldOf(Match match, DefinitionId good) => TestMapEvents.Holds(match).Holds.Single(hold => hold.Good == good);
}
