using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Schemes;

namespace NexusClash.Ui.Hud.Market;

/// <summary>What the ticker writes for each kind of <see cref="TickerEntry"/>.</summary>
public static class TickerText
{
    /// <summary><paramref name="entry"/> as <paramref name="reader"/>'s ticker has it; <paramref name="reader"/> is null for a Spectator.</summary>
    public static string Format(TickerEntry entry, MatchGoods goods, SideId? reader) => $"{Clock(entry.Tick)} {NewsOf(entry, goods, reader)}";

    /// <summary>True for news of a kind that a Scheme can make up, so that looking into it may find something.</summary>
    public static bool CanBeFalse(TickerEntry entry) => entry is TraderAnnounced or SideInTrouble;

    private static string NewsOf(TickerEntry entry, MatchGoods goods, SideId? reader)
    {
        bool isReader = entry.Side != null && entry.Side == reader && !entry.IsDisguised;
        string who = entry.IsDisguised ? Gentleman(entry.Side, reader) : entry.Side is not SideId side ? "unknown" : isReader ? "you" : SideNames.Of(side);
        return entry switch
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
            SideInTrouble trouble => $"tomorrow's paper: {SideNames.Of(trouble.Of)} is in trouble",
            BooksOpened => $"{who} open{(isReader ? string.Empty : "s")} {(isReader ? "your" : "its")} books to everyone",
            FalseNews lie => $"{NewsOf(lie.Shown, goods, reader)} (made up by {who})",
            LotSold sold => $"{who} win{(isReader ? string.Empty : "s")} {AuctionText.Lot(sold.Lot, sold.Patent)} for {CreditsText.Whole(sold.Paid)}",
            PatentLicensed licence => $"{who} let{(isReader ? string.Empty : "s")} {(licence.Licensee == reader ? "you" : SideNames.Of(licence.Licensee))} use {MatchConfig.GetCardDisplayName(licence.Patent)}",
            ShockAnnounced shock => $"forecast: {MatchConfig.GetShockDisplayName(shock.Shock)}",
            ForecastRead read => $"{who} pay{(isReader ? string.Empty : "s")} to read how hard {MatchConfig.GetShockDisplayName(read.Shock)} will be",
            PocketSearched { Found: DefinitionId found } => $"an Inspector takes a {MatchConfig.GetCardDisplayName(found)} from {who}",
            PocketSearched => $"an Inspector finds nothing on {who}",
            _ => throw new System.ArgumentException($"The ticker can't write {entry.Kind}.", nameof(entry)),
        };
    }

    /// <summary>The match time of <paramref name="tick"/>, as the match timer has it.</summary>
    public static string Clock(long tick) => Span(tick / TickRate.TicksPerSecond);

    /// <summary><paramref name="seconds"/> as minutes and seconds.</summary>
    public static string Span(long seconds) => $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>"Cyan takes a Share of Lime from Orange", "you buy an open Share of Lime" or "Lime sells a Share of its own".</summary>
    private static string OfShare(ShareTraded trade, string who, SideId? reader)
    {
        bool isOpen = trade.From == null && !trade.IsFromDisguised;
        string verb = !trade.IsPurchase ? "sell" : isOpen ? "buy" : "take";
        string ending = trade.Side == reader && !trade.IsDisguised ? string.Empty : "s";
        string article = trade.IsPurchase && isOpen ? "an open Share" : "a Share";
        string of = trade.Of == reader ? "yours" : trade.Of == trade.Side && !trade.IsDisguised ? "its own" : SideNames.Of(trade.Of);
        string from = trade.IsFromDisguised ? $" from {Gentleman(trade.From, reader)}" : trade.From is not SideId holder ? string.Empty : holder == reader ? " from you" : $" from {SideNames.Of(holder)}";
        return $"{who} {verb}{ending} {article} of {of}{from}";
    }

    /// <summary>"a gentleman", and for those who may know it for whom he trades.</summary>
    private static string Gentleman(SideId? client, SideId? reader) =>
        client is not SideId side ? "a gentleman" : side == reader ? "your gentleman" : $"a gentleman for {SideNames.Of(side)}";
}
