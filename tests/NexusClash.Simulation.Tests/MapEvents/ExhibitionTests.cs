using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Exhibition's kind of contest: everybody chooses in secret what to show, and the finest that nobody else has wins.</summary>
public sealed class ExhibitionTests
{
    private const int MedalPerMille = 1200;

    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_exhibition"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = TestMapEvents.Stay,
        Places = [PlaceSharing.Everyone],
        Contest = new ShowInSecret(Amount: 5),
        Rewards = [new GiveMedal(new CardRecord { Id = new("test_medal"), Target = CardTargetKind.OwnSide, Effects = [new MedalGood(MedalPerMille)] })],
    });

    /// <summary>Ore is finer than Wood. Until the end rivals only see that something is on the table.</summary>
    [Fact]
    public void TheFinestWinsAMedalAndNobodySeesItBefore()
    {
        Match match = Open(MatchFormat.OneVsOne);
        EntityId carrier = TestMapEvents.Workers(match, SideId.Orange, 1)[0];
        EntityId[] cyan = TestMapEvents.Workers(match, SideId.Cyan, 1);
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Ore, carrier);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, null).Crates.Count == 1, 20));
        Assert.Equal([new ShownCrate(SideId.Orange, null)], Seen(match, SideId.Cyan).Crates);
        Assert.Equal(SideId.Orange, Seen(match, null).Finest);
        Assert.Null(Seen(match, SideId.Orange).Finest);
        Assert.Equal(OrderRejection.EventHasEnough, TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, carrier));

        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan);
        TestKeyframes.AssertPlaysOn(match, () => TestMapEvents.OnFlatGround(_events), each => TestMatches.RunUntil(each, () => each.LastEvent != null, 20));
        CardInPlay medal = Assert.Single(match.CardsInPlay);
        Assert.Equal((SideId.Orange, ShippedGoods.Ore), (medal.Target.Side, medal.Named));
    }

    [Fact]
    public void TwoThatBringTheSameAreBothOut()
    {
        Match match = Open(MatchFormat.FreeForAllThree);
        foreach ((SideId side, DefinitionId good) in new[] { (SideId.Cyan, ShippedGoods.Ore), (SideId.Orange, ShippedGoods.Ore), (SideId.Lime, ShippedGoods.Wood) })
        {
            TestMapEvents.Deliver(match, side, good, TestMapEvents.Workers(match, side, 1));
        }

        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, 30));
        Assert.Equal([(SideId.Lime, 1), (SideId.Cyan, 2), (SideId.Orange, 2)], match.LastEvent!.Sides.Select(share => (share.Side, share.Rank)).OrderBy(share => share.Rank).ThenBy(share => share.Side));
        Assert.Equal(ShippedGoods.Wood, Assert.Single(match.CardsInPlay).Named);
    }

    /// <summary>A fifth more for what it made, and nothing more for what it bought: or it would buy and sell in a circle. The Market says so beforehand.</summary>
    [Fact]
    public void AMedalRaisesWhatOnesOwnGoodsBring()
    {
        Match match = Open(MatchFormat.OneVsOne);
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Ore, TestMapEvents.Workers(match, SideId.Orange, 1));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 1);
        Market market = match.Market!;
        Credits usual = market.EarnedBy(ShippedGoods.Ore, 10);
        Assert.Equal(new Credits(usual.Hundredths * MedalPerMille / 1000), match.EarnedBy(SideId.Orange, ShippedGoods.Ore, 10));
        Assert.Equal(usual, match.EarnedBy(SideId.Cyan, ShippedGoods.Ore, 10));

        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 10, SideId.Orange));
        GoodRecord ore = market.Goods.Single(good => good.Id == ShippedGoods.Ore);
        Assert.Equal(match.EarnedBy(SideId.Orange, ShippedGoods.Ore, 10),
            SideCards.EarnedBy(TestDeals.Seen(match, SideId.Orange), match.Mode.Economy!, SideId.Orange, ore, market.PricedShelfOf(ShippedGoods.Ore), 10, match.Mode.Events));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 10, SideId.Orange));
        Assert.True(TestLand.CreditsOf(match, SideId.Orange) <= before);
    }

    /// <summary>Each Bot has drawn one of many Goods to show. For a while it can afford only a few of them, and once it has Credits and Workers again it shows one after all.</summary>
    [Fact]
    public void BotsThatCanAffordLessForAWhileStillShowSomething()
    {
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.FreeForAllFour)];
        MapEventRecord worthwhile = _events.Catalogue[0] with { RoughWorth = 100000, RoughWorkers = 1 };
        Match match = Open(MatchFormat.FreeForAllFour, _events with { Catalogue = [worthwhile] }, HeedEverything);
        MatchRunner runner = new(match, [.. sides.Select(side => new MatchBot(side))], record: false);
        foreach (SideId side in sides)
        {
            match.BooksOf(side)!.Receive(Credits.Of(10000));
            match.AddBuilding(side, TestMatches.Hq, new Vector3(side is SideId.Cyan or SideId.Lime ? -24f : 24f, 0f, side is SideId.Cyan or SideId.Orange ? -24f : 24f));
        }

        runner.Run(4 * TickRate.TicksPerSecond);
        foreach (SideId side in sides)
        {
            SideBooks books = match.BooksOf(side)!;
            books.Owe(books.Credits);
            books.Receive(new Credits(match.EarnedBy(side, ShippedGoods.Wood, 5).Hundredths * 2));
        }

        runner.Run(4 * TickRate.TicksPerSecond);
        Assert.Empty(Seen(match, null).Crates);
        foreach (SideId side in sides)
        {
            match.BooksOf(side)!.Receive(Credits.Of(10000));
            TestMapEvents.Workers(match, side, 2);
        }

        runner.Run(20 * TickRate.TicksPerSecond);
        Assert.Equal(sides, match.LastEvent?.Sides.Select(share => share.Side).Order());
    }

    private static MatchModeRecord HeedEverything(MatchModeRecord mode)
    {
        BusinessBotRecord bot = ShippedDefinitions.Create().ModeOrDefault(TestBots.Mode).BusinessBot!;
        return mode.Economy == null ? mode : mode with { BusinessBot = bot with { Characters = [.. bot.Characters.Select(each => each with { Daring = new BotDaringRecord { MostHands = 1 } })] } };
    }

    private static Match Open(MatchFormat format, MapEventsRecord? events = null, Func<MatchModeRecord, MatchModeRecord>? edit = null)
    {
        Match match = TestMapEvents.OnFlatGround(events ?? _events, format, with: from => from.With(modes: [.. from.Modes.Select(edit ?? (same => same))]));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static ShowInSecretView Seen(Match match, SideId? viewer) => Assert.IsType<ShowInSecretView>(TestMapEvents.Seen(match, viewer).Current!.Contest);
}
