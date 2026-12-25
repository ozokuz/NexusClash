using System.Numerics;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What a Side is worth, and who may know how it comes to that.</summary>
public sealed class WorthTests
{
    [Fact]
    public void WorthIsWhatASideOwnsMinusTwiceItsDebt()
    {
        Match match = TestDebt.OnFlatGround();

        // A Warehouse costs 40 Wood at a normal price of 10 and uses a Claim.
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, Vector3.Zero);
        TestDebt.Give(match, SideId.Cyan, 70, ShippedGoods.Of(wood: 5, ore: 10, metal: 30));
        TestLand.RunSeconds(match, 1);

        // 70, then what the Goods would sell for (Metal isn't traded), 100 for the Claim and half of 400.
        Credits goods = match.Market!.EarnedBy(ShippedGoods.Wood, 5) + match.Market.EarnedBy(ShippedGoods.Ore, 10);
        Assert.Equal(new WorthBreakdown(Credits.Of(70), goods, Credits.Of(100), Credits.Of(200), default, default), match.WorthOf(SideId.Cyan));
        Assert.Equal(Credits.Of(370) + goods, match.WorthOf(SideId.Cyan)!.Value.Worth);

        TestDebt.Give(match, SideId.Cyan, -130, ShippedGoods.Of(wood: 5, ore: 10));
        TestLand.RunSeconds(match, 1);
        Assert.Equal(Credits.Of(300 - 260) + goods, match.WorthOf(SideId.Cyan)!.Value.Worth);
        Assert.Equal(Credits.Of(130), match.WorthOf(SideId.Cyan)!.Value.Debt);
    }

    [Fact]
    public void EverybodySeesTheWorthAndDebtOfASideAndOnlyItselfAndSpectatorsItsParts()
    {
        Match match = TestDebt.OnFlatGround();
        TestDebt.Give(match, SideId.Cyan, -50, ShippedGoods.Of(wood: 30));
        TestLand.RunSeconds(match, 1);

        SideView own = Decoded(match, Viewer.Of(SideId.Cyan));
        SideView rival = Decoded(match, Viewer.Of(SideId.Orange));
        SideView spectator = Decoded(match, Viewer.Spectator);

        Credits worth = match.Market!.EarnedBy(ShippedGoods.Wood, 30) - Credits.Of(100);
        Assert.Equal(new SideWorthView(worth, Credits.Of(50), match.WorthOf(SideId.Cyan)), own.Worth);
        Assert.Equal(own.Worth, spectator.Worth);
        Assert.Equal(new SideWorthView(worth, Credits.Of(50), null), rival.Worth);
        Assert.Null(rival.Books);
        Assert.Null(rival.Goods);
    }

    [Fact]
    public void AKeyframeKeepsTheWorthOfEverySideBetweenTwoUpdates()
    {
        Match match = TestDebt.OnFlatGround();
        TestLand.RunSeconds(match, 1);
        TestDebt.Give(match, SideId.Cyan, -100, ShippedGoods.Of(wood: 25));
        Match restored = TestDebt.OnFlatGround();
        restored.RestoreKeyframe(match.CaptureKeyframe());

        Assert.Equal(match.WorthOf(SideId.Cyan), restored.WorthOf(SideId.Cyan));
        TestLand.RunSeconds(match, 2 * TestEconomy.SettlementSeconds);
        TestLand.RunSeconds(restored, 2 * TestEconomy.SettlementSeconds);
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }

    private static SideView Decoded(Match match, Viewer viewer) =>
        MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, viewer), [])).View.SideOf(SideId.Cyan)!;
}
