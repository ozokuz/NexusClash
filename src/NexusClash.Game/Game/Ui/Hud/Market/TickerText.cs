using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Schemes;

namespace NexusClash.Ui.Hud.Market;

/// <summary>What the ticker writes for each kind of <see cref="TickerEntry"/>.</summary>
public static class TickerText
{
    /// <summary><paramref name="entry"/> as <paramref name="reader"/>'s ticker has it; <paramref name="reader"/> is null for a Spectator.</summary>
    public static string Format(TickerEntry entry, MatchGoods goods, SideId? reader)
    {
        bool isReader = entry.Side != null && entry.Side == reader;
        string who = entry.Side is not SideId side ? "unknown" : isReader ? "you" : SideNames.Of(side);
        string news = entry switch
        {
            GoodTraded trade => $"{who} {(trade.IsPurchase ? "buy" : "sell")}{(isReader ? string.Empty : "s")} {trade.Amount} {goods.GetDisplayName(trade.Good)}",
            ShareTraded share => OfShare(share, who, reader),
            ContractSigned signed => $"{who} sign{(isReader ? string.Empty : "s")} for {signed.Amount} {goods.GetDisplayName(signed.Good)}",
            ContractKept kept => $"{who} deliver{(isReader ? string.Empty : "s")} {kept.Amount} {goods.GetDisplayName(kept.Good)}",
            ContractFailed failed => $"{who} break{(isReader ? string.Empty : "s")} the contract for {failed.Amount} {goods.GetDisplayName(failed.Good)}",
            TraderAnnounced trader => $"a Trader {(trader.Wants ? "wants" : "brings")} {trader.Amount} {goods.GetDisplayName(trader.Good)}",
            GoodBorrowed loan => $"{who} borrow{(isReader ? string.Empty : "s")} {loan.Amount} {goods.GetDisplayName(loan.Good)}, due {Clock(loan.DueAt)}",
            SalesTaxed tax => $"{who} tax{(isReader ? string.Empty : "es")} everybody's sales: {CreditsText.Whole(tax.Amount)}",
            SchemeSold sold => $"a {MatchConfig.GetCardDisplayName(sold.Scheme)} was sold at the Back Market",
            SenderExposed exposed => SchemesText.Exposed(exposed.Side, exposed.Victim, exposed.Scheme, exposed.WasCaught, reader),
            LotSold sold => $"{who} win{(isReader ? string.Empty : "s")} {AuctionText.Lot(sold.Lot, sold.Patent)} for {CreditsText.Whole(sold.Paid)}",
            PatentLicensed licence => $"{who} let{(isReader ? string.Empty : "s")} {(licence.Licensee == reader ? "you" : SideNames.Of(licence.Licensee))} use {MatchConfig.GetCardDisplayName(licence.Patent)}",
            _ => throw new System.ArgumentException($"The ticker can't write {entry.Kind}.", nameof(entry)),
        };
        return $"{Clock(entry.Tick)} {news}";
    }

    /// <summary>The match time of <paramref name="tick"/>, as the match timer has it.</summary>
    public static string Clock(long tick) => Span(tick / TickRate.TicksPerSecond);

    /// <summary><paramref name="seconds"/> as minutes and seconds.</summary>
    public static string Span(long seconds) => $"{seconds / 60}:{seconds % 60:00}";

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
