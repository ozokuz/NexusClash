using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Offers;

/// <summary>The card itself: who may make an offer, who answers it, what ends it, and who gets to see it.</summary>
public sealed class OfferTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    [Fact]
    public void WithoutAMarketPostGoodsCanBeGivenAwayButNothingComesBack()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        OfferTerms both = TestOffers.WoodForOre(10, 10);
        Assert.Equal((Cyan, true), (trade.OffersOf(Cyan).DriverOf(Cyan, both), trade.OffersOf(Orange).HasMarketPost));

        // One that is being taken down is of no more use than none, and the panel says so before anybody asks.
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, trade.Post).Succeeded);
        Assert.Equal(((SideId?)null, false), (trade.OffersOf(Cyan).DriverOf(Cyan, both), trade.OffersOf(Orange).HasMarketPost));
        Assert.Equal(OrderRejection.NeedsMarketPost, trade.Make(both).Rejection);
        Assert.True(TestMatches.Order(match, Orange, MatchOrder.DebugDestroy(Orange, trade.Post)).Succeeded);
        int wood = trade.Has(Cyan, TestCarts.Wood);

        Assert.Equal(OrderRejection.NeedsMarketPost, trade.Make(TestOffers.WoodForOre(10, 10)).Rejection);
        trade.Agree(new OfferTerms(Orange, [OfferItem.Of(TestCarts.Wood, 30)], [], 1, OfferRisk.Sender));

        trade.RunUntil(() => trade.OffersOf(Cyan).Deals.Count == 0, 150f);
        Assert.Equal((wood - 30, 30), (trade.Has(Cyan, TestCarts.Wood), match.Stores!.HeldAt(trade.TheirStore, StoreRole.Depot, TestCarts.Wood)));
    }

    /// <summary>Nobody can answer for somebody else, an offer waits only so long, and it is gone at once when what it promises is.</summary>
    [Fact]
    public void AnOfferIsOpenUntilItsTimeIsUpOrItCannotBeKept()
    {
        var trade = TestOffers.Begin(changes: "modes.long_combined.Offers.AnswerSeconds=5");
        Match match = trade.Match;
        EntityId first = trade.Make(TestOffers.WoodForOre(80, 10)).Created;
        Assert.Equal(OrderRejection.OfferIsOpen, trade.Make(TestOffers.WoodForOre(10, 10)).Rejection);
        Assert.Equal(OrderRejection.OfferIsGone, trade.Answer(first, by: Cyan).Rejection);

        TestColonies.Empty(match, trade.Store, TestCarts.Wood);
        TestColonies.Empty(match, TestColonies.HqOf(match), TestCarts.Wood);
        Assert.Equal([(Cyan, OfferEnd.CannotBeKept), (Orange, OfferEnd.CannotBeKept)], EndsOf(match, 1f));
        Assert.Equal(OrderRejection.OfferIsGone, trade.Answer(first).Rejection);

        match.StageGoods(trade.Store, StoreRole.Depot, [new GoodAmount(TestCarts.Wood, 20)]);
        trade.Make(TestOffers.WoodForOre(10, 10));
        Assert.Equal([(Cyan, OfferEnd.Lapsed), (Orange, OfferEnd.Lapsed)], EndsOf(match, 6f));
    }

    [Fact]
    public void AMutedSideCannotOfferUntilItIsHeardAgain()
    {
        var trade = TestOffers.Begin();
        trade.Make(TestOffers.WoodForOre(10, 10));

        Assert.True(TestMatches.Order(trade.Match, Orange, MatchOrder.MuteOffers(Orange, Cyan, true)).Succeeded);

        Assert.Empty(trade.OffersOf(Cyan).Open);
        Assert.Equal(OrderRejection.TakesNoOffers, trade.Make(TestOffers.WoodForOre(10, 10)).Rejection);
        Assert.True(TestMatches.Order(trade.Match, Orange, MatchOrder.MuteOffers(Orange, Cyan, false)).Succeeded);
        Assert.True(trade.Make(TestOffers.WoodForOre(10, 10)).Succeeded);
    }

    /// <summary>The yes tells whoever says it what it lacks itself, and never what the other has beyond what was offered.</summary>
    [Fact]
    public void AnOfferForMoreThanTheOtherHasDoesNotSaySo()
    {
        var trade = TestOffers.Begin();
        OrderOutcome made = trade.Make(TestOffers.WoodForOre(10, 200));
        Assert.True(made.Succeeded);
        TestMatches.RunTicks(trade.Match, 60);
        Assert.Single(trade.OffersOf(Cyan).Open);

        Assert.Equal(OrderRejection.LacksOffered, trade.Answer(made.Created).Rejection);
        Assert.Single(trade.OffersOf(Cyan).Open);
    }

    [Fact]
    public void OnlyTheTwoSidesAndSpectatorsSeeOffersAndDeals()
    {
        var trade = TestOffers.Begin();
        trade.Agree(TestOffers.WoodForOre(20, 20));
        trade.Make(TestOffers.WoodForOre(10, 10));

        MatchView ours = Sent(trade.Match, Viewer.Of(Cyan));
        MatchView theirs = Sent(trade.Match, Viewer.Of(Orange));
        Assert.Equal(Observer.Observe(trade.Match, Viewer.Of(Cyan)).SideOf(Cyan)!.Offers, ours.SideOf(Cyan)!.Offers);
        Assert.Null(ours.SideOf(Orange)!.Offers);
        Assert.Equal(ours.SideOf(Cyan)!.Offers!.Open, theirs.SideOf(Orange)!.Offers!.Open);
        Assert.Equal((true, false), (ours.SideOf(Cyan)!.Offers!.Deals.Single().IsDriver, theirs.SideOf(Orange)!.Offers!.Deals.Single().IsDriver));
        MatchView all = Sent(trade.Match, Viewer.Spectator);
        Assert.NotNull(all.SideOf(Cyan)!.Offers);
        Assert.NotNull(all.SideOf(Orange)!.Offers);
    }

    [Fact]
    public void AReplayKeepsWhatWasOffered()
    {
        var order = MatchOrder.MakeOffer(Cyan, TestOffers.WoodForOre(30, 40, times: 5, risk: OfferRisk.Receiver));
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], 30, false, null, MatchEndReason.None);

        Replay read = ReplayCodec.Decode(ReplayCodec.Encode(new Replay(header, [new AppliedOrder(5, MatchOrderPhase.BetweenTicks, order)], 30, [new StateHashEntry(30, 1)])));

        Assert.Equal(order.Offer, Assert.Single(read.Orders).Order.Offer);
    }

    private static (SideId, OfferEnd)[] EndsOf(Match match, float seconds)
    {
        for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
        {
            OfferEnded[] ended = [.. match.Step().Events.OfType<OfferEnded>()];
            if (ended.Length > 0)
            {
                return [.. ended.Select(end => (end.Side, end.End))];
            }
        }

        return [];
    }

    private static MatchView Sent(Match match, Viewer to)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, to));
        using PacketReader reader = new(writer.ToArray());
        return MatchViewCodec.Read(reader);
    }
}
