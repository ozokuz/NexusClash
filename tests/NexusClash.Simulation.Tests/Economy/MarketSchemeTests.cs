using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Cards that move the price of a Good or spread false news about it: the price is real for everybody, and only a Spectator is sent what isn't.</summary>
public sealed class MarketSchemeTests
{
    private static readonly DefinitionId _good = ShippedGoods.Crystal;

    /// <summary>The Shelf of 20 looks like 5, which doubles the price. The rest can't be bought, and when it is found the Good is cheaper for a moment.</summary>
    [Fact]
    public void AHiddenShelfMakesTheGoodDearerForEverybodyAndIsFoundAgain()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Credits before = match.Market!.PriceOf(_good);

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Dearer, _good));

        foreach (SideId side in MatchFormats.Sides(MatchFormat.FreeForAllThree))
        {
            MarketGoodView seen = Seen(match, side);
            Assert.Equal((before * 2, 5, 0), (seen.Price, seen.Shelf, seen.Lent));
        }

        Assert.Equal(15, Assert.Single(TestDeals.Seen(match, null).Cards).Hidden);
        Assert.Equal(0, Assert.Single(TestDeals.Seen(match, SideId.Orange).Cards).Hidden);
        Assert.Equal(OrderRejection.ShelfTooEmpty, TestEconomy.Buy(match, _good, 6));
        Assert.Equal(OrderRejection.GoodHitLately, TestMarketSchemes.PlayOn(match, SideId.Orange, TestMarketSchemes.Cheaper, _good));

        TestLand.RunSeconds(match, TestMarketSchemes.Seconds);
        Assert.InRange(match.Market.PriceOf(_good).Hundredths, before.Hundredths * 85 / 100, before.Hundredths * 95 / 100);
        Assert.Equal(20, match.Market.ShelfOf(_good));
        TestLand.RunSeconds(match, TestMarketSchemes.AfterSeconds);
        Assert.Equal(before, match.Market.PriceOf(_good));
    }

    /// <summary>Nobody pays the price of a moment ago: who names what it saw is asked again, and the answer to a trade has what it really cost.</summary>
    [Fact]
    public void ATradeAtAPriceThatIsNoLongerTrueIsRefusedAndTheSlipHasTheRealOne()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Credits shown = Seen(match, SideId.Orange).Price;
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Dearer, _good);
        Credits credits = TestLand.CreditsOf(match, SideId.Orange);

        Assert.Equal(OrderRejection.PriceChanged, TestMatches.Order(match, SideId.Orange, MatchOrder.BuyGood(SideId.Orange, _good, 1, shown)).Rejection);
        Assert.Equal(credits, TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal(OrderRejection.PriceChanged, TestMatches.Order(match, SideId.Orange, MatchOrder.SellGood(SideId.Orange, ShippedGoods.Wood, 10, Credits.Of(1000))).Rejection);

        Credits real = Seen(match, SideId.Orange).Price;
        OrderOutcome slip = TestMatches.Order(match, SideId.Orange, MatchOrder.BuyGood(SideId.Orange, _good, 1, real));
        Assert.Equal((OrderRejection.None, shown * 2), (slip.Rejection, slip.Sum));
        Assert.Equal(credits - real, TestLand.CreditsOf(match, SideId.Orange));
    }

    /// <summary>A line goes by the price the Exchange really asks, which the Scheme moved, and a selling one stops when its own sales have brought that down again.</summary>
    [Fact]
    public void AutomaticLinesActOnTheMovedPrice()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Credits wood = match.Market!.PriceOf(ShippedGoods.Wood);
        TestMatches.Order(match, SideId.Orange, MatchOrder.SetSellLine(SideId.Orange, ShippedGoods.Wood, 0, wood + Credits.Of(1)));
        TestMatches.Order(match, SideId.Lime, MatchOrder.SetBuyLine(SideId.Lime, ShippedGoods.Ore, 40, match.Market.PriceOf(ShippedGoods.Ore) - Credits.Of(1)));
        TestLand.RunSeconds(match, 1);
        Assert.Equal((30, 30), Stocks());

        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Dearer, ShippedGoods.Wood);
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Cheaper, ShippedGoods.Ore);
        TestLand.RunSeconds(match, 3);

        Assert.InRange(Stocks().Wood, 0, 20);
        Assert.Equal(40, Stocks().Ore);

        (int Wood, int Ore) Stocks() => (TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood], TestMatches.GoodsOf(match, SideId.Lime)[ShippedGoods.Ore]);
    }

    /// <summary>What a player is sent of a ship that isn't coming is byte for byte the news of a real one, and nothing in it says who made it up or that anybody did. A Spectator reads both.</summary>
    [Fact]
    public void AShipThatIsNotComingReadsLikeARealOneToEveryPlayer()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        Credits before = match.Market!.PriceOf(_good);
        long tick = match.Tick;

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Cheaper, _good));

        MatchView player = TestDeals.Seen(match, SideId.Orange);
        TraderAnnounced shown = Assert.IsType<TraderAnnounced>(player.Market!.Ticker[^1]);
        Assert.Equal(new TraderAnnounced(tick, _good, shown.Amount, Wants: false), shown);
        Assert.Null(player.Market.Trader);
        Assert.Empty(player.Tells);
        Assert.Empty(player.Cards);
        Assert.Equal(new Credits(before.Hundredths / 2), Seen(match, SideId.Orange).Price);
        Assert.Equal(20, Seen(match, SideId.Orange).Shelf);

        MatchView spectator = TestDeals.Seen(match, null);
        Assert.Equal(new FalseNews(tick, SideId.Cyan, shown), spectator.Market!.Ticker[^1]);
        Assert.Equal((SideId.Cyan, TellPlace.News), (spectator.Tells[0].Sender, spectator.Tells[0].Place));

        TestLand.RunSeconds(match, TestMarketSchemes.Seconds);
        Assert.True(match.Market.PriceOf(_good) > before);
    }

    [Theory]
    [InlineData("test_dearer")]
    [InlineData("test_cheaper")]
    public void NobodyIsSentWhoMovedThePrice(string scheme)
    {
        byte[] SentAfter(SideId sender)
        {
            Match match = TestMarketSchemes.OnFlatGround();
            Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, sender, new DefinitionId(scheme), _good));
            TestLand.RunSeconds(match, 1);
            return MatchSnapshot.Encode(Observer.Observe(match, Viewer.Of(SideId.Lime)), []);
        }

        Assert.Equal(SentAfter(SideId.Cyan), SentAfter(SideId.Orange));
    }

    /// <summary>Whoever looks first is paid, but not the sender itself. Looking into true news, or trying the Tell of false news by its number, gives nothing away.</summary>
    [Fact]
    public void AnyRivalFindsTheTellOfAPriceThatWasMoved()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Dearer, ShippedGoods.Wood);
        long tick = match.Tick;
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Cheaper, _good);
        EntityId news = match.SchemeHits[1].Id;
        Credits before = TestLand.CreditsOf(match, SideId.Lime);

        Assert.Empty(TestDeals.Seen(match, SideId.Cyan).Tells);
        Assert.Equal(OrderRejection.TellGone, TestMatches.Order(match, SideId.Lime, MatchOrder.ExposeScheme(SideId.Lime, news)).Rejection);
        Assert.Equal(OrderRejection.NewsHolds, LookInto(match, SideId.Lime, tick - 1));
        Assert.Equal(OrderRejection.NewsHolds, LookInto(match, SideId.Cyan, tick));
        Assert.Equal(OrderRejection.None, LookInto(match, SideId.Lime, tick));
        Assert.Equal(OrderRejection.NewsHolds, LookInto(match, SideId.Orange, tick));
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Lime));

        Assert.Equal(before + Credits.Of(200), TestLand.CreditsOf(match, SideId.Lime));
        IEnumerable<SenderExposed> read = TestDeals.Seen(match, SideId.Orange).Market!.Ticker.OfType<SenderExposed>();
        Assert.Equal([(SideId.Cyan, TestMarketSchemes.Cheaper), (SideId.Cyan, TestMarketSchemes.Dearer)], read.Select(entry => (entry.Side!.Value, entry.Scheme)));
    }

    /// <summary>Two Sides that spread news in one tick are each behind their own: that is what a Spectator reads, and whoever looks into one finds out who sent that one.</summary>
    [Fact]
    public void TwoFalseStoriesOfOneTickEachHaveTheirOwnSender()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        long tick = match.Tick;
        match.GiveScheme(SideId.Cyan, TestMarketSchemes.Cheaper);
        int wood = match.Market!.Goods.ToList().FindIndex(each => each.Id == ShippedGoods.Wood);
        match.Submit(SideId.Cyan, MatchOrder.PlaySchemeOnGood(SideId.Cyan, TestMarketSchemes.Cheaper, wood));
        TestMarketSchemes.PlayOn(match, SideId.Orange, TestMarketSchemes.Cheaper, _good);

        IEnumerable<FalseNews> read = TestDeals.Seen(match, null).Market!.Ticker.OfType<FalseNews>();
        Assert.Equal([(tick, SideId.Cyan), (tick, SideId.Orange)], read.Select(news => (news.Tick, news.Side!.Value)));

        Assert.Equal(OrderRejection.NewsHolds, LookInto(match, SideId.Lime, tick, ShippedGoods.Ore));
        Assert.Equal(OrderRejection.None, LookInto(match, SideId.Lime, tick, _good));
        Assert.Equal(SideId.Orange, Assert.Single(TestDeals.Seen(match, SideId.Lime).Market!.Ticker.OfType<SenderExposed>()).Side);
    }

    [Fact]
    public void AKeyframeKeepsTheMovedPricesTheFalseNewsAndTheDisguises()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Dearer, ShippedGoods.Wood);
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Cheaper, _good);
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Rumour, SideId.Orange);
        TestMarketSchemes.PlayOn(match, SideId.Lime, TestMarketSchemes.Gentleman, SideId.Lime);
        TestShares.Buy(match, SideId.Lime, SideId.Orange);

        TestKeyframes.AssertPlaysOn(match, () => TestMarketSchemes.OnFlatGround(), each => TestLand.RunSeconds(each, TestMarketSchemes.Seconds + 1));
    }

    private static OrderRejection LookInto(Match match, SideId side, long tick, DefinitionId? about = null) =>
        TestMatches.Order(match, side, MatchOrder.LookIntoNews(side, tick, new CardTarget(Good: about ?? _good))).Rejection;

    private static MarketGoodView Seen(Match match, SideId side) => TestDeals.Seen(match, side).Market!.Goods.Single(good => good.Good == _good);
}
