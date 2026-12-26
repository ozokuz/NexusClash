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
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Locked Crate's kind of contest: tests whose outcome is the Team's own, and one hidden bid.</summary>
public sealed class LockedCrateTests
{
    private const int TestSeconds = 5;

    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_crate"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = TestMapEvents.Stay,
        Places = [PlaceSharing.Everyone],
        Contest = new SealedBid([new(ShippedGoods.Crystal, 6, 0b01), new(ShippedGoods.Ore, 8, 0b10)], Tests: 2, TestSeconds, LeastBid: 10),
        Rewards = [new SellLot(LosersPerMille: 500)],
        Unanswered = [new LotToMarket()],
    });

    [Fact]
    public void TheHighestBidGetsTheLotAndTheOthersPayHalfForNothing()
    {
        Match match = TestMapEvents.OnFlatGround(_events, MatchFormat.FreeForAllThree);
        Credits[] before = [.. Sides(match).Select(side => TestLand.CreditsOf(match, side))];
        SendEverybody(match);
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Cyan, 200));
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Orange, 100));
        Assert.Equal(OrderRejection.None, Bid(match, Sides(match)[2], 80));
        Assert.Equal(OrderRejection.BidOutOfRange, Bid(match, SideId.Cyan, 5));

        // Changed in the end: the third had as much before Cyan did, so it has the crate.
        Assert.Equal(OrderRejection.None, Bid(match, Sides(match)[2], 150));
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Cyan, 150));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 1);

        Assert.Equal([before[0] - Credits.Of(75), before[1] - Credits.Of(50), before[2] - Credits.Of(150)], Sides(match).Select(side => TestLand.CreditsOf(match, side)));
        DefinitionId good = match.LastEvent!.Contest is SealedBidView { Content: 0 } ? ShippedGoods.Crystal : ShippedGoods.Ore;
        int had = good == ShippedGoods.Ore ? 40 : 0;
        Assert.Equal([had, had, had + (good == ShippedGoods.Ore ? 8 : 6)], Sides(match).Select(side => match.Goods.Available(side, GoodsContext.SideWide, good)));
    }

    /// <summary>A rival's view is the same whether the other bid or not, and whatever a test said.</summary>
    [Fact]
    public void ARivalLearnsWhichTestsWereDoneAndNothingElse()
    {
        Match match = TestMapEvents.OnFlatGround(_events);
        SendEverybody(match);
        Assert.True(TestMatches.RunUntil(match, () => Seen(match, SideId.Cyan).Tests.Any(test => test is { Side: SideId.Cyan, Says: not null }), 20f));
        SealedBidView own = Seen(match, SideId.Cyan);
        LotContent truth = ((SealedBid)_events.Catalogue[0].Contest).Contents[Seen(match, null).Content!.Value];
        Assert.True(own.CanBe(truth));
        Assert.Single(((SealedBid)_events.Catalogue[0].Contest).Contents, own.CanBe);

        SealedBidView rival = Seen(match, SideId.Orange);
        Assert.Contains(rival.Tests, test => test is { Side: SideId.Cyan, Says: null });
        Assert.Null(rival.Content);
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Cyan, 120));
        Assert.Equal(rival, Seen(match, SideId.Orange));
        Assert.Equal(Credits.Of(120), Assert.Single(Seen(match, SideId.Cyan).Bids).Price);

        // It can't be spent twice.
        Credits left = TestLand.CreditsOf(match, SideId.Cyan) - Credits.Of(120);
        Assert.Equal(OrderRejection.NotEnoughCredits, Bid(match, SideId.Cyan, (int)left.Whole + 121));
        Assert.Equal(OrderRejection.None, Bid(match, SideId.Cyan, (int)left.Whole + 120));
    }

    [Fact]
    public void WithoutSomebodyThereNobodyBidsAndTheLotGoesToMarket()
    {
        Match match = TestMapEvents.OnFlatGround(_events);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        Assert.Equal(OrderRejection.NobodyThere, Bid(match, SideId.Cyan, 100));
        int[] shelves = [.. new[] { ShippedGoods.Crystal, ShippedGoods.Ore }.Select(match.Market!.ShelfOf)];
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + TestMapEvents.Stay + 1);
        int[] after = [.. new[] { ShippedGoods.Crystal, ShippedGoods.Ore }.Select(match.Market!.ShelfOf)];
        Assert.True(after[0] == shelves[0] + 6 || after[1] == shelves[1] + 8);
    }

    private static void SendEverybody(Match match)
    {
        foreach (SideId side in Sides(match))
        {
            EntityId[] workers = TestMapEvents.Workers(match, side, 1);
            TestMapEvents.RunTo(match, side == SideId.Cyan ? TestMapEvents.FirstCall + 1 : match.Tick / (float)TickRate.TicksPerSecond);
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, side, MatchOrder.AttendEvent(side, workers, TestMapEvents.Seen(match, null).Current!.Id, 1)).Rejection);
        }

        Assert.True(TestMatches.RunUntil(match, () => Sides(match).All(side => Seen(match, side).IsThere), 15f));
    }

    private static SideId[] Sides(Match match) => [.. MatchFormats.Sides(match.Settings.Format)];

    private static SealedBidView Seen(Match match, SideId? viewer) => (SealedBidView)TestMapEvents.Seen(match, viewer).Current!.Contest!;

    private static OrderRejection Bid(Match match, SideId side, int credits) =>
        TestMatches.Order(match, side, MatchOrder.BidAtEvent(side, TestMapEvents.Seen(match, null).Current!.Id, Credits.Of(credits))).Rejection;
}
