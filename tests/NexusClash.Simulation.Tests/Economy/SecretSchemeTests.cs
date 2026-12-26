using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Cards that change what Sides know or believe of each other: a rumour about one, its books laid open, and trades by a gentleman nobody knows.</summary>
public sealed class SecretSchemeTests
{
    private const SideId Sender = SideId.Cyan;
    private const SideId Victim = SideId.Orange;
    private const SideId Third = SideId.Lime;

    [Fact]
    public void ARumourMakesTheSharesOfASideCheaperForEverybodyButNotItsWorth()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        SharePrices before = match.SharePricesOf(Victim)!.Value;
        Credits worth = match.WorthOf(Victim)!.Value.Worth;
        Assert.Equal(OrderRejection.FriendlyTarget, TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Rumour, Sender));
        match.BackMarket!.PocketOf(Sender).Clear();

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Rumour, Victim));

        foreach (SideId side in new[] { Sender, Victim, Third })
        {
            SideView seen = TestDeals.Seen(match, side).SideOf(Victim)!;
            Assert.Equal(before.Open.Hundredths * 3 / 4, seen.Shares!.Prices.Open.Hundredths, 2d);
            Assert.Equal(before.Sale.Hundredths * 3 / 4, seen.Shares.Prices.Sale.Hundredths, 2d);
            Assert.Equal((750, worth), (seen.Shares.PricePerMille, seen.Worth!.Worth));
        }

        Assert.Equal(new SideInTrouble(match.Tick - 1, Victim), TestDeals.Seen(match, Third).Market!.Ticker[^1]);
        TestLand.RunSeconds(match, TestMarketSchemes.Seconds);
        Assert.Equal(before.Open, match.SharePricesOf(Victim)!.Value.Open);
    }

    /// <summary>A Side that grew is worth more to whoever bought into it cheaply, but the discount itself earns nothing. One bought at the full price is sold first, and brings all of it.</summary>
    [Fact]
    public void AShareBoughtDuringARumourSellsForThatPartOfItsPriceOnly()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, Third, Victim));
        TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Rumour, Victim);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, Sender, Victim));
        TestMatches.RunUntil(match, () => match.ShareWaitOf(Third, Victim) == 0, 60);
        Assert.Equal(750, TestDeals.Seen(match, Victim).SideOf(Victim)!.Shares!.PricePerMille);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, Third, Victim));
        TestLand.RunSeconds(match, TestMarketSchemes.Seconds);

        Assert.Equal((0.75d, 1d), (PartOf(Sender), PartOf(Third)));
        TestDebt.Give(match, Victim, 10_000, []);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(0.75d, PartOf(Sender));

        Credits all = match.SharePricesOf(Victim)!.Value.Sale;
        Assert.Equal(all, PaidFor(Third));
        Assert.Equal(0.75d, PartOf(Third));
        Credits part = match.SharePricesOf(Victim, Sender)!.Value.Sale;
        Assert.Equal(part, PaidFor(Sender));

        double PartOf(SideId seller) => System.Math.Round((double)TestDeals.Seen(match, seller).SideOf(Victim)!.Shares!.Prices.Sale.Hundredths / match.SharePricesOf(Victim)!.Value.Sale.Hundredths, 2);

        Credits PaidFor(SideId seller)
        {
            Credits before = TestLand.CreditsOf(match, seller);
            Assert.Equal(OrderRejection.None, TestShares.Sell(match, seller, Victim));
            return TestLand.CreditsOf(match, seller) - before;
        }
    }

    /// <summary>The rumour is over at once, but its Tell is not: only the Side it was about finds anything in the paper.</summary>
    [Fact]
    public void ASideEndsARumourByShowingEverybodyItsStockpileForAWhile()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Assert.Equal(OrderRejection.NothingToAffect, Open());
        long tick = match.Tick;
        TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Rumour, Victim);
        Assert.Null(TestDeals.Seen(match, Third).SideOf(Victim)!.Goods);

        Assert.Equal(OrderRejection.None, Open());

        SideView seen = TestDeals.Seen(match, Third).SideOf(Victim)!;
        Assert.Equal((1000, 30), (seen.Shares!.PricePerMille, seen.Goods!.Value[ShippedGoods.Wood]));
        Assert.Null(seen.Books);
        Assert.Equal(OrderRejection.NewsHolds, TestMatches.Order(match, Third, MatchOrder.LookIntoNews(Third, tick, new CardTarget(Side: Victim))).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Victim, MatchOrder.LookIntoNews(Victim, tick, new CardTarget(Side: Victim))).Rejection);
        TestLand.RunSeconds(match, TestMarketSchemes.OpenSeconds);
        Assert.Null(TestDeals.Seen(match, Third).SideOf(Victim)!.Goods);

        OrderRejection Open() => TestMatches.Order(match, Victim, MatchOrder.OpenBooks(Victim)).Rejection;
    }

    /// <summary>The sender alone reads them, and only for as long as the card works. The victim is sent a light at its HQ and not whose doing it is.</summary>
    [Fact]
    public void OnlyTheSenderReadsTheBooksOfItsVictim()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        EntityId hq = match.AddBuilding(Victim, TestMatches.Hq, default(System.Numerics.Vector3));
        TestMatches.Order(match, Victim, MatchOrder.SetSellLine(Victim, ShippedGoods.Ore, 5, Credits.Of(99)));
        match.GiveScheme(Victim, TestMarketSchemes.Dearer);

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Reader, Victim));

        SideView read = TestDeals.Seen(match, Sender).SideOf(Victim)!;
        Assert.Equal((match.BooksOf(Victim)!.Credits, 30), (read.Books!.Credits, read.Goods!.Value[ShippedGoods.Wood]));
        Assert.Equal((ShippedGoods.Ore, TestMarketSchemes.Dearer), (Assert.Single(read.MarketLines!).Good, Assert.Single(read.Pocket!.Held)));
        AssertClosed(TestDeals.Seen(match, Third).SideOf(Victim)!);
        AssertClosed(TestDeals.Seen(match, Sender).SideOf(Third)!);
        AssertClosed(TestDeals.Seen(match, Victim).SideOf(Sender)!);
        Assert.Empty(TestDeals.Seen(match, Third).Cards);
        TellView tell = Assert.Single(TestDeals.Seen(match, Victim).Tells);
        Assert.Equal((hq, null), (tell.Building, tell.Sender));

        TestLand.RunSeconds(match, TestMarketSchemes.Seconds);
        AssertClosed(TestDeals.Seen(match, Sender).SideOf(Victim)!);

        static void AssertClosed(SideView side) => Assert.True(side is { Books: null, Goods: null, MarketLines: null, Pocket: null });
    }

    /// <summary>A Branch's books are its buyer's, which nobody paid to read.</summary>
    [Fact]
    public void AVictimThatIsBoughtDoesNotOpenTheBooksOfItsBuyer()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        TestBuyouts.Hold(match, Third, Victim, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 2);
        TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Reader, Victim);
        TestLand.RunSeconds(match, 3);
        Assert.Equal(Third, match.OwnerOf(Victim));

        MatchView seen = TestDeals.Seen(match, Sender);

        Assert.All([seen.SideOf(Victim)!, seen.SideOf(Third)!], side => Assert.True(side is { Books: null, Goods: null, MarketLines: null, Pocket: null }));
    }

    /// <summary>
    /// Nobody is sent who bought, not even with a Broker's Office, and the Shares he bought are a gentleman's until the third trade. A trade too small for the ticker isn't one of the three.
    /// </summary>
    [Fact]
    public void AGentlemanTradesThreeTimesAndIsThenKnown()
    {
        Match match = WithOffice();
        TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Gentleman, Sender);
        Assert.Equal(OrderRejection.AlreadySet, TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Gentleman, Sender));
        Assert.Empty(TestDeals.Seen(match, Third).Tells);

        Assert.Equal(OrderRejection.None, TestShares.Buy(match, Sender, Victim));
        TestEconomy.Buy(match, ShippedGoods.Wood, 1, Sender);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Wood, 10, Sender));

        MatchView seen = TestDeals.Seen(match, Third);
        Assert.Equal([(null, true), (null, true)], seen.Market!.Ticker.Where(entry => entry is ShareTraded or GoodTraded).Select(entry => (entry.Side, entry.IsDisguised)));
        Assert.DoesNotContain(seen.SideOf(Victim)!.Shares!.Holders, holder => holder == Sender);
        Assert.Single(seen.SideOf(Victim)!.Shares!.Holders, holder => holder == SideId.Neutral);
        Assert.Single(TestDeals.Seen(match, Sender).SideOf(Victim)!.Shares!.Holders, holder => holder == Sender);
        Assert.Single(TestDeals.Seen(match, null).SideOf(Victim)!.Shares!.Holders, holder => holder == Sender);
        Assert.Equal(TellPlace.Exchange, Assert.Single(seen.Tells).Place);

        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 10, Sender));

        seen = TestDeals.Seen(match, Third);
        Assert.Null(seen.Market!.Ticker[^1].Side);
        Assert.Single(seen.SideOf(Victim)!.Shares!.Holders, holder => holder == Sender);
        TestEconomy.Sell(match, ShippedGoods.Ore, 10, Sender);
        Assert.Equal(Sender, TestDeals.Seen(match, Third).Market!.Ticker[^1].Side);
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, Third));
    }

    /// <summary>A rival names the gentleman, not whoever is behind him; a right guess gets the same answer as a wrong one.</summary>
    [Fact]
    public void AShareCanBeTakenFromAGentlemanWithoutLearningWhoHeIs()
    {
        Match match = TestMarketSchemes.OnFlatGround(MatchFormat.FreeForAllFour);
        TestMarketSchemes.PlayOn(match, Sender, TestMarketSchemes.Gentleman, Sender);
        TestShares.Buy(match, Sender, Victim);

        Assert.Equal(OrderRejection.ShareNotHeld, TestShares.Buy(match, Third, Victim, Sender));
        Assert.Equal(OrderRejection.ShareNotHeld, TestShares.Buy(match, Third, Victim, SideId.Magenta));
        Credits paid = TestShares.PriceOf(match, Victim, Sender);
        Credits before = TestLand.CreditsOf(match, Sender);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, Third, Victim, SideId.Neutral));

        Assert.Equal(before.Hundredths + (paid.Hundredths / 2), TestLand.CreditsOf(match, Sender).Hundredths);
        Assert.Equal(new ShareTraded(match.Tick - 1, Third, Victim, null, true) { IsFromDisguised = true }, TestDeals.Seen(match, SideId.Magenta).Market!.Ticker[^1]);
        Assert.Single(TestDeals.Seen(match, Victim).SideOf(Victim)!.Shares!.Holders, holder => holder == Third);
    }

    private static Match WithOffice()
    {
        MatchDefinitions deals = TestBuyouts.WithDeals();
        deals = deals.With(modes: [.. deals.Modes.Select(mode => mode.Economy == null ? mode : mode with { Economy = mode.Economy with { Schemes = TestMarketSchemes.Schemes, TickerLength = 12 } })]);
        Match match = TestLand.OnFlatGround(definitions: deals, format: MatchFormat.FreeForAllThree);
        foreach (SideId side in new[] { Sender, Victim, Third })
        {
            TestDebt.Give(match, side, 5000, ShippedGoods.Of(wood: 30, ore: 30));
        }

        match.AddBuilding(Third, TestDeals.Office, default(System.Numerics.Vector3));
        TestLand.RunSeconds(match, 1);
        return match;
    }
}
