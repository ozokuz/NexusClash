using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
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

    /// <summary>How many each Side has sent to the Trader, a Hero as many as it counts for: "sent: Cyan 3, Orange 2"; empty for none.</summary>
    public static string Sent(ValueList<RaceCount> sent) => sent.Count == 0 ? string.Empty : $"sent: {string.Join(", ", sent.Select(count => $"{SideNames.Of(count.Side)} {count.Sent}"))}";

    /// <summary>What a contract asks for and pays. <paramref name="stock"/> is what the Side that signed it has, when the reader may know.</summary>
    public static string Contract(Contract contract, MatchGoods goods, int? stock)
    {
        string what = $"{contract.Amount} {goods.GetDisplayName(contract.Good)} by {TickerText.Clock(contract.DueAt)}";
        return stock is int have ? $"{System.Math.Min(have, contract.Amount)} of {what}" : what;
    }

    /// <summary>What a contract will ask for that only the reader knows of yet, and when everybody will.</summary>
    public static string Coming(ComingContract contract, long tick, MatchGoods goods) => $"{contract.Amount} {goods.GetDisplayName(contract.Good)}, comes in {Left(contract.ComesAt, tick)}";

    public static string Pay(ComingContract contract) => $"pays {CreditsText.Whole(contract.Pays)}, or costs {CreditsText.Whole(contract.Penalty)}";

    /// <summary>What a contract pays and what failing it costs.</summary>
    public static string Pay(Contract contract) => $"pays {CreditsText.Whole(contract.Pays)}, or costs {CreditsText.Whole(contract.Penalty)}";

    public static string Loan(Loan loan, MatchGoods goods, int stock) =>
        $"{System.Math.Min(stock, loan.Amount)} of {loan.Amount} {goods.GetDisplayName(loan.Good)} by {TickerText.Clock(loan.DueAt)}";

    private static string Left(long at, long tick) => TickerText.Span((at - tick + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond);
}
