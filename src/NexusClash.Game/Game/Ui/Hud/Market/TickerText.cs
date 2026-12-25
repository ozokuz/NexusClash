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
            _ => throw new System.ArgumentException($"The ticker can't write {entry.Kind}.", nameof(entry)),
        };
        return $"{seconds / 60}:{seconds % 60:00} {news}";
    }
}
