using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Pact of Silence's kind of contest: nobody may sell one Good, and the first who does ends it for all.</summary>
public sealed class PactTests
{
    private const int Grace = 5;
    private const int StepSeconds = 10;

    private static readonly MapEventsRecord _events = TestMapEvents.With(new MapEventRecord
    {
        Id = new("test_pact"),
        RumourSeconds = TestMapEvents.Rumour,
        StaySeconds = TestMapEvents.Stay,
        Places = [PlaceSharing.Everyone],
        Contest = new KeepSilent(LatelySeconds: 60, Grace, StepSeconds, [Step(1), Step(2)]),
        Rewards = [new PayEverybody(150)],
    });

    [Fact]
    public void AllAreGratefullyPaidWhenNobodySells()
    {
        Match match = Open();
        Assert.Equal(ShippedGoods.Ore, Seen(match).Good);
        Credits price = match.Market!.PriceOf(ShippedGoods.Ore);

        // Other Goods do no harm, nor does this one for a moment.
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, 1, SideId.Cyan));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 1, SideId.Cyan));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + Grace + StepSeconds + 2);
        Assert.Equal(2, Seen(match).Steps);
        Assert.True(match.Market.PriceOf(ShippedGoods.Ore) > price);

        Credits[] before = [TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Orange)];
        TestKeyframes.AssertPlaysOn(match, () => TestMapEvents.OnFlatGround(_events), each => TestMapEvents.RunTo(each, TestMapEvents.FirstCall + TestMapEvents.Stay + 1));
        Assert.Equal(before.Select(credits => credits + Credits.Of(150)), new[] { SideId.Cyan, SideId.Orange }.Select(side => TestLand.CreditsOf(match, side)));
        Assert.Empty(match.CardsInPlay);
    }

    /// <summary>The one who sells first has the high price. Whoever comes after has not.</summary>
    [Fact]
    public void TheFirstSaleEndsItForEverybody()
    {
        Match match = Open();
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + Grace + StepSeconds + 2);
        Credits top = match.EarnedBy(SideId.Orange, ShippedGoods.Ore, 1);
        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 1, SideId.Orange));
        Assert.Equal(before + top, TestLand.CreditsOf(match, SideId.Orange));

        TestMatches.RunTicks(match, 1);
        Assert.Equal([SideId.Orange], Assert.IsType<KeepSilentView>(match.LastEvent!.Contest).Sellers);
        Assert.Equal(before + top, TestLand.CreditsOf(match, SideId.Orange));
        Assert.Empty(match.CardsInPlay);
        Assert.True(match.EarnedBy(SideId.Cyan, ShippedGoods.Ore, 1).Hundredths < top.Hundredths * 9 / 10);
    }

    /// <summary>Both have just sold Ore, and only one of them Wood.</summary>
    private static Match Open()
    {
        Match match = TestMapEvents.OnFlatGround(_events);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 1, SideId.Cyan));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 1, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, 1, SideId.Orange));
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static KeepSilentView Seen(Match match) => Assert.IsType<KeepSilentView>(TestMapEvents.Seen(match, SideId.Cyan).Current!.Contest);

    private static CardRecord Step(int number) => new() { Id = new($"test_silence_{number}"), Target = CardTargetKind.Good, Effects = [new MovePrice(1200)] };
}
