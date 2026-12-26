using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestDebt"/>'s Match mode in which Sides are split into Shares, on flat ground without buildings or Units.</summary>
internal static class TestShares
{
    public const int WaitSeconds = 4;

    /// <summary>A Share costs a tenth of the Worth, a tenth more for each sold, and twice that when somebody holds it, who gets half. It pays its holder a twentieth of the sales.</summary>
    public static ShareRecord Shares { get; } = new()
    {
        OpeningOwn = 4,
        WorthPerMille = 100,
        StepPerMille = 100,
        LeastPrice = 20,
        HeldPricePerMille = 2000,
        HolderPerMille = 500,
        WaitSeconds = WaitSeconds,
        DividendPerMille = 50,
    };

    public static EconomyRecord Economy { get; } = TestDebt.Economy with { Shares = Shares };

    /// <summary>A match in which every Side has 5000 Credits and nothing else, and so is worth that.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree)
    {
        Match match = TestEconomy.OnFlatGround(Economy, format: format);
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestDebt.Give(match, side, 5000, []);
        }

        TestLand.RunSeconds(match, 1);
        return match;
    }

    /// <summary><paramref name="buyer"/> buys a Share of <paramref name="of"/> from <paramref name="holder"/>, null for an open one, at whatever it costs now.</summary>
    public static OrderRejection Buy(Match match, SideId buyer, SideId of, SideId? holder = null) =>
        TestMatches.Order(match, buyer, MatchOrder.BuyShare(buyer, of, holder, PriceOf(match, of, holder))).Rejection;

    public static OrderRejection Sell(Match match, SideId seller, SideId of) =>
        TestMatches.Order(match, seller, MatchOrder.SellShare(seller, of, match.SharePricesOf(of, seller)!.Value.Sale)).Rejection;

    public static Credits PriceOf(Match match, SideId of, SideId? holder)
    {
        SharePrices prices = match.SharePricesOf(of)!.Value;
        return holder == null ? prices.Open : prices.Held;
    }
}
