using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Tender's kind of contest: whoever asks for least gets the job, and then has to do it.</summary>
public sealed class TenderTests
{
    private const int OfferSeconds = 10;
    private const int DeliverSeconds = 25;

    /// <summary>10 Wood and 5 Ore cost 160 Credits at the Call: nobody may ask for more than 240.</summary>
    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_tender"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = TestMapEvents.Stay,
        Places = [PlaceSharing.Everyone],
        Contest = new LowestOffer([new(ShippedGoods.Wood, 10), new(ShippedGoods.Ore, 5)], MostPerMille: 1500, StepPerMille: 100, OfferSeconds, LateSeconds: 3, MostLateSeconds: 5, DeliverSeconds, PerTrip: 5),
        Rewards = [new PayTender(FinePerMille: 500)],
        Unanswered = TestMapEvents.Barge.Unanswered,
    });

    [Fact]
    public void WhoAsksForLeastAndBringsItAllIsPaidThat()
    {
        Match match = Open(out EntityId[] cyan, out EntityId[] orange);
        Assert.Equal(OrderRejection.BidOutOfRange, Bid(match, SideId.Cyan, 241));
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Cyan, 240));
        Assert.Equal(OrderRejection.BidOutOfRange, Bid(match, SideId.Orange, 235));
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Orange, 200));
        Assert.Equal(OrderRejection.NoBidsNow, Bid(match, SideId.Orange, 150));
        Assert.Equal(OrderRejection.EventHasEnough, TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, orange));
        Credits[] before = [TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Orange)];
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + OfferSeconds + 2);

        Assert.Equal(OrderRejection.NoBidsNow, Bid(match, SideId.Cyan, 100));
        Assert.Equal(OrderRejection.EventHasEnough, TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Wood, cyan));
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, orange[0]);
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Ore, orange[1]);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, DeliverSeconds));
        Assert.Equal([before[0], before[1] + Credits.Of(200)], new[] { SideId.Cyan, SideId.Orange }.Select(side => TestLand.CreditsOf(match, side)));
        Assert.Equal((40 - 10, 40 - 5), (match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood), match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ore)));
        Assert.Empty(match.CardsInPlay);
    }

    [Fact]
    public void WhoIsLatePaysAFineAndHasItsGoodsBack()
    {
        Match match = Open(out _, out EntityId[] orange);
        Bid(match, SideId.Orange, 100);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + OfferSeconds + 2);
        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        TestMapEvents.Deliver(match, SideId.Orange, ShippedGoods.Wood, orange);
        TestKeyframes.AssertPlaysOn(match, Create, each => TestMapEvents.RunTo(each, TestMapEvents.FirstCall + OfferSeconds + DeliverSeconds + 1));

        // Its time is up before the event would have to close.
        Assert.NotNull(match.LastEvent);
        Assert.Equal(before - Credits.Of(50), TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal(40, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(2, match.CardsInPlay.Count);
    }

    /// <summary>The one with the job is out: nobody is fined, nobody is paid.</summary>
    [Fact]
    public void WithoutTheSideThatHasTheJobItIsOff()
    {
        Match match = TestMapEvents.OnFlatGround(_events, MatchFormat.FreeForAllThree);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Bid(match, SideId.Orange, 100);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + OfferSeconds + 2);
        TestMatches.Order(match, SideId.Orange, MatchOrder.Surrender(SideId.Orange));
        TestMatches.RunTicks(match, 2);
        Assert.Empty(match.LastEvent!.Sides);
        Assert.Equal(2, match.CardsInPlay.Count);
    }

    /// <summary>A partner that brought something and is out by the end is paid nothing: whoever finished the job has all of it.</summary>
    [Fact]
    public void APartnerThatIsOutTakesNoShareOfThePay()
    {
        Match match = TestMapEvents.OnFlatGround(_events, MatchFormat.TwoVsTwo);
        SideId partner = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != SideId.Cyan && match.AreAllies(side, SideId.Cyan));
        EntityId[] own = TestMapEvents.Workers(match, SideId.Cyan, 1);
        EntityId[] theirs = TestMapEvents.Workers(match, partner, 2);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Bid(match, SideId.Cyan, 100);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + OfferSeconds + 2);
        TestMapEvents.Deliver(match, partner, ShippedGoods.Wood, theirs);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        TestMatches.Order(match, partner, MatchOrder.Surrender(partner));
        TestMatches.RunTicks(match, 2);
        Credits[] before = [TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, partner)];
        TestMapEvents.Deliver(match, SideId.Cyan, ShippedGoods.Ore, own);
        Assert.True(TestMatches.RunUntil(match, () => match.LastEvent != null, DeliverSeconds));
        Assert.Equal([before[0] + Credits.Of(100), before[1]], new[] { SideId.Cyan, partner }.Select(side => TestLand.CreditsOf(match, side)));
    }

    private static Match Create() => TestMapEvents.OnFlatGround(_events);

    private static Match Open(out EntityId[] cyan, out EntityId[] orange)
    {
        Match match = Create();
        cyan = TestMapEvents.Workers(match, SideId.Cyan, 2);
        orange = TestMapEvents.Workers(match, SideId.Orange, 2);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static OrderRejection Bid(Match match, SideId side, int credits) =>
        TestMatches.Order(match, side, MatchOrder.BidAtEvent(side, TestMapEvents.Seen(match, null).Current!.Id, Credits.Of(credits))).Rejection;
}
