using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;

namespace NexusClash.Ui.Hud.Market;

/// <summary>What the ticker writes for each kind of <see cref="TickerEntry"/>.</summary>
public static class TickerText
{
    /// <summary><paramref name="entry"/> as <paramref name="reader"/>'s ticker has it; <paramref name="reader"/> is null for a Spectator.</summary>
    public static string Format(TickerEntry entry, MatchGoods goods, SideId? reader)
    {
        bool isReader = entry.Side != null && entry.Side == reader;
        string who = entry.Side is not SideId side ? "unknown" : isReader ? "you" : SideNames.Of(side);
        int seconds = (int)(entry.Tick / TickRate.TicksPerSecond);
        string news = entry switch
        {
            GoodTraded trade => $"{who} {(trade.IsPurchase ? "buy" : "sell")}{(isReader ? string.Empty : "s")} {trade.Amount} {goods.GetDisplayName(trade.Good)}",
            ShareTraded share => OfShare(share, who, reader),
            _ => throw new System.ArgumentException($"The ticker can't write {entry.Kind}.", nameof(entry)),
        };
        return $"{seconds / 60}:{seconds % 60:00} {news}";
    }

    /// <summary>"Cyan takes a Share of Lime from Orange", "you buy an open Share of Lime" or "Lime sells a Share of its own".</summary>
    private static string OfShare(ShareTraded trade, string who, SideId? reader)
    {
        string verb = !trade.IsPurchase ? "sell" : trade.From == null ? "buy" : "take";
        string ending = trade.Side == reader ? string.Empty : "s";
        string article = trade.IsPurchase && trade.From == null ? "an open Share" : "a Share";
        string of = trade.Of == reader ? "yours" : trade.Of == trade.Side ? "its own" : SideNames.Of(trade.Of);
        string from = trade.From is not SideId holder ? string.Empty : holder == reader ? " from you" : $" from {SideNames.Of(holder)}";
        return $"{who} {verb}{ending} {article} of {of}{from}";
    }
}
