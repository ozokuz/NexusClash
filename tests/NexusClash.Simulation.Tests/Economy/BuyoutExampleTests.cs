using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>"A worked example" in docs/ideas/modes/short-economy.md, from the first Share to the end of the match.</summary>
public sealed class BuyoutExampleTests
{
    private const SideId Clankers = SideId.Cyan;
    private const SideId Elarans = SideId.Orange;
    private const SideId Mire = SideId.Lime;

    [Fact]
    public void TheClankersBuyTheElaransOnTheSecondTryAndWithThemTheGildedMire()
    {
        Match match = TestLand.OnFlatGround(size: 64, definitions: Definitions(), format: MatchFormat.FreeForAllThree);

        // 1,100 in Claims, 1,900 in buildings (550 for the Warehouses, 1,350 for the HQ), 600 in Goods and a Debt of 700.
        match.AddBuilding(Elarans, TestMatches.Hq, new Vector3(20f, 0f, 20f));
        for (int i = 0; i < 11; i++)
        {
            match.AddBuilding(Elarans, TestLand.Warehouse, new Vector3(-24f + (6 * (i % 6)), 0f, i < 6 ? -10f : -20f));
        }

        // Both hold three Shares of the Gilded Mire, for the dividends.
        TestBuyouts.Hold(match, Clankers, Mire, 3);
        TestBuyouts.Hold(match, Elarans, Mire, 3);
        TestDebt.Give(match, Elarans, -700, ShippedGoods.Of(crystal: 20));
        TestDebt.Give(match, Clankers, 2500, []);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(2200, Rounded(match.WorthOf(Elarans)!.Value.Worth));

        Step(match, Clankers, null, price: 220, clankersPaid: 220, elaranWorth: 2200);
        Step(match, Clankers, null, price: 275, clankersPaid: 495, elaranWorth: 2200);
        Step(match, Clankers, null, price: 330, clankersPaid: 825, elaranWorth: 2200);
        Step(match, Elarans, null, price: 385, clankersPaid: 825, elaranWorth: 1430);
        Step(match, Clankers, null, price: 286, clankersPaid: 1111, elaranWorth: 1430);
        Step(match, Clankers, null, price: 322, clankersPaid: 1432, elaranWorth: 1430);
        Assert.Empty(match.FinalCalls);
        Step(match, Clankers, Elarans, price: 715, clankersPaid: 2147, elaranWorth: 2145);
        Assert.Equal((Elarans, Clankers), Assert.Single(match.FinalCalls.Select(call => (call.Side, call.Buyer))));

        // The Elarans borrow 1,072, all they can, and take one back: the clock stops, they are worth nothing, and the Clankers got half of it.
        Step(match, Elarans, Clankers, price: 1072, clankersPaid: 1611, elaranWorth: 0);
        Assert.Empty(match.FinalCalls);

        // The Clankers take it again for the least a held Share can cost, and the clock starts from the top.
        Step(match, Clankers, Elarans, price: 40, clankersPaid: 1651, elaranWorth: 40);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 2);
        Assert.False(match.IsBranch(Elarans));
        TestLand.RunSeconds(match, 1);

        // 849 Credits of their own minus a Debt of 1,780: they owe 931, which counts twice against the 3,600 they got. The Goods didn't move.
        Assert.Equal(Clankers, match.OwnerOf(Elarans));
        Assert.True(match.IsDefeated(Elarans));
        Assert.Equal(-931, Rounded(TestLand.CreditsOf(match, Clankers)));
        Assert.Equal(3600 - 1862, Rounded(match.WorthOf(Clankers)!.Value.Worth));
        Assert.Equal(20, TestMatches.GoodsOf(match, Elarans)[ShippedGoods.Crystal]);

        // Three and three Shares of the Gilded Mire make six.
        Assert.Equal((Mire, Clankers), Assert.Single(match.FinalCalls.Select(call => (call.Side, call.Buyer))));
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);
        Assert.Equal([(Elarans, Clankers), (Mire, Clankers)], match.Buyouts.Select(buyout => (buyout.Side, buyout.Buyer)));
        Assert.Equal((true, new TeamId(0), MatchEndReason.BoughtOut), (match.Outcome.IsOver, match.Outcome.WinningTeam, match.Outcome.EndReason));
    }

    /// <summary>Waits as long as it must, has <paramref name="buyer"/> buy one of the Elarans' Shares, and checks the row of the table.</summary>
    private static void Step(Match match, SideId buyer, SideId? holder, int price, int clankersPaid, int elaranWorth)
    {
        TestLand.RunSeconds(match, TestShares.WaitSeconds);
        Credits before = TestLand.CreditsOf(match, buyer);
        Assert.Equal(OrderRejection.None, TestShares.Buy(match, buyer, Elarans, holder));
        Assert.Equal(price, Rounded(before - TestLand.CreditsOf(match, buyer)));
        TestLand.RunSeconds(match, 1);
        Assert.Equal(clankersPaid, Rounded(Credits.Of(2500) - TestLand.CreditsOf(match, Clankers)));
        Assert.Equal(elaranWorth, Rounded(match.WorthOf(Elarans)!.Value.Worth));
    }

    /// <summary>
    /// Buildings and Goods that come to the numbers of the ideas page by <see cref="TestDebt"/>'s Worth: the 11 Warehouses count 50 each and the HQ 1,350.
    /// The Exchange keeps nothing and has so much Crystal that 20 more bring 30 each. No settlement comes in between.
    /// </summary>
    private static MatchDefinitions Definitions()
    {
        MatchDefinitions from = TestLand.Definitions(economy: TestBuyouts.Economy with { SaleFeePerMille = 0, SettlementSeconds = 1000, Shares = TestShares.Shares with { StepPerMille = 250 } });
        return from.With(
            goods: [.. from.Goods.Select(good => good.Id == ShippedGoods.Crystal ? good with { NormalShelf = MarketPrices.MaxShelf } : good)],
            buildings:
            [
                .. from.Buildings.Select(building => building.Id == TestLand.Warehouse ? building with { Cost = ShippedGoods.Of(wood: 10) }
                    : building.Id == TestMatches.Hq ? building with { Cost = ShippedGoods.Of(wood: 60, ore: 50, crystal: 50) } : building),
            ]);
    }

    private static long Rounded(Credits credits) => credits < default(Credits) ? -Rounded(default(Credits) - credits) : (credits + new Credits(50)).Whole;
}
