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

    private static Match Open(MatchFormat format)
    {
        Match match = TestMapEvents.OnFlatGround(_events, format);
        TestMapEvents.RunTo(match, TestMapEvents.FirstCall + 1);
        return match;
    }

    private static ShowInSecretView Seen(Match match, SideId? viewer) => Assert.IsType<ShowInSecretView>(TestMapEvents.Seen(match, viewer).Current!.Contest);
}
