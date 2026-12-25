using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud.Deals;

/// <summary>How the HUD and the signs on the Map write contracts, Traders and loans.</summary>
public static class DealsText
{
    /// <summary>What a Trader deals in: "wants 24 Glass at 41.0".</summary>
    public static string Offer(TraderVisit visit, MatchGoods goods) =>
        $"{(visit.Wants ? "wants" : "brings")} {visit.Left} {goods.GetDisplayName(visit.Good)} at {CreditsText.Exact(visit.Each)}";

    /// <summary>The Trader's line: when it lands, or until when it stays, and what it deals in.</summary>
    public static string Trader(TraderVisit visit, long tick, MatchGoods goods) => tick < visit.LandsAt
        ? $"Trader lands in {Left(visit.LandsAt, tick)}: {Offer(visit, goods)}"
        : $"Trader here for {Left(visit.LeavesAt, tick)}: {Offer(visit, goods)}";

    /// <summary>What a contract asks for and pays. <paramref name="stock"/> is what the Side that signed it has, when the reader may know.</summary>
    public static string Contract(Contract contract, MatchGoods goods, int? stock)
    {
        string what = $"{contract.Amount} {goods.GetDisplayName(contract.Good)} by {TickerText.Clock(contract.DueAt)}";
        return stock is int have ? $"{System.Math.Min(have, contract.Amount)} of {what}" : what;
    }

    /// <summary>What a contract pays and what failing it costs.</summary>
    public static string Pay(Contract contract) => $"pays {CreditsText.Whole(contract.Pays)}, or costs {CreditsText.Whole(contract.Penalty)}";

    public static string Loan(Loan loan, MatchGoods goods, int stock) =>
        $"{System.Math.Min(stock, loan.Amount)} of {loan.Amount} {goods.GetDisplayName(loan.Good)} by {TickerText.Clock(loan.DueAt)}";

    private static string Left(long at, long tick) => TickerText.Span((at - tick + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond);
}
