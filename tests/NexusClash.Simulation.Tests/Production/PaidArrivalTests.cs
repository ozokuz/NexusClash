using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>Paid arrivals: a Den brings a Keeper every 6 s, and for 4 Honey the time left halves, once in each countdown and not in its last quarter.</summary>
public sealed class PaidArrivalTests
{
    [Fact]
    public void ItPaysByItselfOnceInEachCountdownWhileThereIsHoney()
    {
        Match match = WithDen(honey: 9, out _);

        AssertNextArrivalAfter(match, 3f);
        Assert.Equal(5, HoneyOf(match));
        AssertNextArrivalAfter(match, 3f);
        Assert.Equal(1, HoneyOf(match));
        AssertNextArrivalAfter(match, 6f);
        Assert.Equal(1, HoneyOf(match));
    }

    [Fact]
    public void ItsPlayerTurnsItOffAndOnAgainInTheMiddleOfACountdown()
    {
        Match match = WithDen(honey: 20, out EntityId den);
        Assert.True(Set(match, den, false).Succeeded);

        TestMatches.RunTicks(match, (2 * TickRate.TicksPerSecond) - 1);
        Assert.Equal(20, HoneyOf(match));

        // 4 of the 6 s are left.
        Assert.True(Set(match, den, true).Succeeded);
        AssertNextArrivalAfter(match, 2f);
        Assert.Equal(16, HoneyOf(match));
    }

    [Fact]
    public void NothingIsTakenForAnArrivalThatIsNearlyThere()
    {
        Match match = WithDen(honey: 0, out _);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(honey: 20));

        // 1 of the 6 s is left; the next countdown is paid for again.
        AssertNextArrivalAfter(match, 1f);
        Assert.Equal(20, HoneyOf(match));
        AssertNextArrivalAfter(match, 3f);
        Assert.Equal(16, HoneyOf(match));
    }

    [Fact]
    public void NothingIsTakenWhileTheUnitCapHoldsTheCountdown()
    {
        Match match = WithDen(honey: 20, out EntityId den);
        for (int i = 0; i < 3; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestKeepers.Keeper, new(4f + i, 0f, 8f));
        }

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal(20, HoneyOf(match));
        Assert.Equal((true, false), (PaidOf(match, den, Viewer.Of(SideId.Cyan))!.IsOn, PaidOf(match, den, Viewer.Of(SideId.Cyan))!.IsPaid));
    }

    [Fact]
    public void WhoCanTurnItOffAndWhen()
    {
        Match match = WithDen(honey: 0, out EntityId den);
        EntityId press = TestKeepers.Put(match, TestKeepers.Press, 30, 30);
        EntityId site = TestKeepers.Put(match, TestKeepers.Den, 20, 30, underConstruction: true);

        Assert.Equal(OrderRejection.NoPaidArrivals, Set(match, press, false).Rejection);
        Assert.Equal(OrderRejection.NotOperational, Set(match, site, false).Rejection);
        Assert.Equal(OrderRejection.AlreadySet, Set(match, den, true).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.SetPaidArrivals, SideId.Orange, den, 0).Rejection);
    }

    /// <summary>The whole Team and a Spectator see what a building takes and gets from its neighbours; an enemy who sees the building sees neither.</summary>
    [Fact]
    public void AnEnemySeesNeitherThePaymentNorTheNeighbours()
    {
        Match match = TestKeepers.OnFlatGround(MatchFormat.TwoVsTwo);
        MatchFormat format = match.Settings.Format;
        SideId ally = MatchFormats.Sides(format).First(side => side != SideId.Cyan && MatchFormats.AreAllies(format, SideId.Cyan, side));
        EntityId den = TestKeepers.Put(match, TestKeepers.Den, 10, 10);
        TestKeepers.Put(match, TestKeepers.Press, 13, 10);
        TestMatches.RunTicks(match, 1);

        PaidArrivalView paid = new(new GoodAmount(TestKeepers.Honey, 4), 0.5f, LeastTimeLeft: 0.25f, IsOn: true, IsPaid: true);
        foreach (Viewer viewer in new[] { Viewer.Of(SideId.Cyan), Viewer.Of(ally), Viewer.Spectator })
        {
            Assert.Equal(paid, PaidOf(match, den, viewer));
            Assert.Equal(new NeighbourBonus(false, 0.16f, 1, 1), DetailOf(match, den, viewer)!.Neighbours);
        }

        Assert.Null(DetailOf(match, den, Viewer.Of(MatchFormats.EnemiesOf(format, SideId.Cyan)[0])));
    }

    private static Match WithDen(int honey, out EntityId den)
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(honey: honey));
        den = TestKeepers.Put(match, TestKeepers.Den, 10, 10);
        return match;
    }

    private static OrderOutcome Set(Match match, EntityId building, bool on) =>
        TestOrders.OnBuilding(match, MatchOrderKind.SetPaidArrivals, building, on ? 1 : 0);

    private static void AssertNextArrivalAfter(Match match, float seconds)
    {
        int before = match.Units.Count;
        Assert.False(TestMatches.RunUntil(match, () => match.Units.Count > before, seconds - 0.15f), "Somebody came too soon.");
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Count > before, 0.25f), "Nobody came in time.");
    }

    private static int HoneyOf(Match match) => TestMatches.GoodsOf(match, SideId.Cyan)[TestKeepers.Honey];

    private static PaidArrivalView? PaidOf(Match match, EntityId building, Viewer viewer) => DetailOf(match, building, viewer)?.Arrivals?.Paid;

    private static BuildingDetail? DetailOf(Match match, EntityId building, Viewer viewer)
    {
        MatchView view = MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View;
        Assert.True(view.TryGetBuilding(building, out BuildingView shown));
        return shown.Detail;
    }
}
