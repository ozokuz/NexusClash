using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>The words for offers, deals and guests. A new kind of thing to offer adds its line to <see cref="Of(OfferItem, MatchGoods, int, MatchView?)"/>.</summary>
public static class OffersText
{
    private const string NoPost = "Goods for Goods needs a Market Post of one of you, or a rival's port that roads lead to. Without it you can only give something away";

    /// <summary>"30 Wood", or for more than one round "30 Wood, 5 times (150)".</summary>
    /// <param name="view">Where an event that needs help is looked up.</param>
    public static string Of(OfferItem item, MatchGoods goods, int times = 1, MatchView? view = null)
    {
        string text = item.Kind == OfferItemKind.Help ? $"help at {NameOf(new EntityId(item.Amount), view)}"
            : item.Kind == OfferItemKind.SharedChoice ? "half of a Choice in a Glade, for half its price: both crews fill one bar"
            : item.Kind == OfferItemKind.Shelter ? $"{item.Amount} {(item.Amount == 1 ? "place" : "places")} in a Shelter until the Storm is over"
            : $"{item.Amount} {(item.Good is { } good ? goods.GetDisplayName(good) : string.Empty)}";
        return times > 1 ? $"{text}, {times} times ({item.Amount * times})" : text;
    }

    /// <summary>All of one side of an offer; "nothing" when that is what it is.</summary>
    public static string Of(IEnumerable<OfferItem> items, MatchGoods goods, int times = 1, MatchView? view = null)
    {
        string text = string.Join(" and ", items.Select(item => Of(item, goods, times, view)));
        return text.Length > 0 ? text : "nothing";
    }

    /// <summary>"Orange offers you a trade": who wants what of whom it is made to.</summary>
    public static string Title(OfferCardView card, MatchView? view)
    {
        System.ArgumentNullException.ThrowIfNull(card);
        if (card.From is not SideId from)
        {
            return (OfferTerms.HelpIn(card.Terms.Asks) ?? OfferTerms.HelpIn(card.Terms.Gives)) is EntityId asker ? $"{NameOf(asker, view)} asks for help" : "An offer";
        }

        string other = SideNames.Of(from);
        return card.Terms.Gives.Count == 0 ? $"{other} asks you for something" : card.Terms.Asks.Count == 0 ? $"{other} wants to give you something" : $"{other} offers you a trade";
    }

    /// <summary>What the Map event <paramref name="mapEvent"/> is called.</summary>
    public static string NameOf(EntityId mapEvent, MatchView? view) =>
        new[] { view?.Events?.Current, view?.Events?.LeftOpen }.FirstOrDefault(each => each?.Id == mapEvent) is MapEventView known ? MatchConfig.GetMapEventDisplayName(known.Event) : "a Map event";

    /// <summary>The Map event that Sides can promise to help at now; null when there is none.</summary>
    public static MapEventView? AskerOf(MatchController match)
    {
        MapEventsRecord? rules = match.Definitions?.ModeOrDefault(match.Config.Mode).Events;
        return new[] { match.LastView?.Events?.Current, match.LastView?.Events?.LeftOpen }.FirstOrDefault(each => each is { Contest: FieldView { Phase: 0 } } && rules?.Get(each.Event).Contest.AsksForHelp == true);
    }

    /// <summary>What a promise of help means.</summary>
    public static string Promise(MatchController match) =>
        $"Everybody hears the promise. Whoever gives no help until the event closes loses {match.Definitions?.ModeOrDefault(match.Config.Mode).Events?.Open?.BrokenPledgeRenown ?? 0} Renown";

    /// <summary>"30 Wood for 40 Bread, 5 times", what the reader gives first.</summary>
    public static string Short(GoodAmount gives, GoodAmount? gets, int times, MatchGoods goods) =>
        $"{gives.Amount} {goods.GetDisplayName(gives.Good)}{(gets is GoodAmount back ? $" for {back.Amount} {goods.GetDisplayName(back.Good)}" : " for nothing")}{(times > 1 ? $", {times} times" : string.Empty)}";

    /// <summary>Whose Carts drive, and where to; empty for an offer without Goods.</summary>
    /// <param name="driver">Whose Carts drive; null when nobody has a Market Post for it.</param>
    /// <param name="port">Whose port both drive to; null for a trade without one.</param>
    public static string Drives(OfferTerms terms, SideId? driver, SideId reader, SideId other, SideId? port = null)
    {
        bool isTrade = OfferTerms.GoodOf(terms.Gives) != null && OfferTerms.GoodOf(terms.Asks) != null;
        return OfferTerms.GoodOf(terms.Gives) == null && OfferTerms.GoodOf(terms.Asks) == null ? string.Empty
            : isTrade && port is SideId host ? $"Your Carts and {SideNames.Of(other)}'s meet at {SideNames.Of(host)}'s port, where a small part of both stays"
            : driver is not SideId by ? NoPost
            : (by == reader, isTrade) switch
            {
                (true, true) => $"Your Carts drive to {SideNames.Of(other)}'s Market Post and back",
                (true, false) => $"Your Carts bring it to {SideNames.Of(other)}'s nearest Depot",
                (false, true) => $"{SideNames.Of(other)}'s Carts come to your Market Post",
                (false, false) => $"{SideNames.Of(other)}'s Carts bring it to your nearest Depot",
            };
    }

    /// <summary>Who bears it when a Cart is raided.</summary>
    public static string Risk(OfferRisk risk) => risk == OfferRisk.Sender
        ? "Goods lost on the way: whoever sent them sends them again"
        : "Goods lost on the way: whoever was to get them goes without";

    /// <summary>A deal is told of once it has waited until no more than this part of its patience is left: what it needs is hauled there first.</summary>
    private const float WaitsFrom = 0.75f;

    /// <summary>The deals that wait for <paramref name="side"/>, with what it has to do: "set out 20 Bread". The one with the least time is first.</summary>
    public static IEnumerable<(DealView Deal, string What)> WaitingFor(SideId side, MatchController match, MatchView view) =>
        match.Config.Offers is not OffersDefinition rules || view.SideOf(side)?.Offers is not OffersView offers ? []
            : offers.Deals.Where(deal => deal.SecondsLeft <= rules.PatienceSeconds * WaitsFrom).OrderBy(deal => deal.SecondsLeft)
                .Select(deal => (deal, WaitsForUs(deal, match.Config.Goods))).Where(deal => deal.Item2.Length > 0);

    /// <summary>What a deal waits for that the reader has to see to; empty when it waits for the other, or for nothing.</summary>
    private static string WaitsForUs(DealView deal, MatchGoods goods) => deal switch
    {
        { End: not null } => string.Empty,
        { IsDriver: false, Owed: > 0, Fetches: GoodAmount again } => $"set out {deal.Owed} {goods.GetDisplayName(again.Good)} again",
        { IsDriver: false, Stage: DealStage.SetsOut, Fetches: GoodAmount part } => $"set out {part.Amount} {goods.GetDisplayName(part.Good)}",
        { IsDriver: true, Stage: DealStage.Brings, OnCarts: 0 } when deal.Brought < deal.Brings.Amount => $"bring {deal.Brings.Amount - deal.Brought} {goods.GetDisplayName(deal.Brings.Good)}",
        _ => string.Empty,
    };

    /// <summary>"The deal with Lime waits for you to bring 20 Bread, 1:12 left".</summary>
    public static string Waits(DealView deal, string what) =>
        $"The deal with {SideNames.Of(deal.Other)} waits for you to {what}, {(deal is { PromisedBy: not null, Rest: 0 } ? "before the Storm" : $"{ShockText.Clock(deal.SecondsLeft)} left")}";

    /// <summary>How far a deal is, with what it waits for.</summary>
    /// <param name="watched">For a Spectator: the Side whose deal it is, which is named then.</param>
    public static string State(DealView deal, MatchGoods goods, SideId? watched = null)
    {
        string host = deal.IsDriver ? $"{SideNames.Of(deal.Other)} sets" : watched is SideId own ? $"{SideNames.Of(own)} sets" : "You set";
        string carts = !deal.IsDriver ? $"{SideNames.Of(deal.Other)}'s Carts" : watched is SideId driver ? $"{SideNames.Of(driver)}'s Carts" : "Your Carts";
        string owed = deal.Owed > 0 && deal.Fetches is GoodAmount again ? $"{host} out {deal.Owed} {goods.GetDisplayName(again.Good)} again" : string.Empty;
        string state = deal.Stage switch
        {
            DealStage.Brings when deal.Port is SideId port => $"At {SideNames.Of(port)}'s port. {(deal.Brought < deal.Brings.Amount ? $"{carts} bring {goods.GetDisplayName(deal.Brings.Good)}: {deal.Brought}/{deal.Brings.Amount} there{OnTheWay(deal)}" : $"{SideNames.Of(deal.Other)}'s Carts aren't there yet")}",
            DealStage.SetsOut when deal.Fetches is GoodAmount part => $"{host} out {part.Amount} {goods.GetDisplayName(part.Good)} first",
            DealStage.Brings => $"{carts} bring {goods.GetDisplayName(deal.Brings.Good)}: {deal.Brought}/{deal.Brings.Amount} there{OnTheWay(deal)}",
            DealStage.Fetches when owed.Length > 0 => owed,
            DealStage.Fetches => $"{carts} take home what is left{OnTheWay(deal)}",
            DealStage.IsOff => $"Off: {Why(deal.End ?? DealEnd.CalledOff)}. {carts} fetch what is theirs{(deal.Waiting > 0 ? $", {deal.Waiting} still there" : string.Empty)}",
            _ => string.Empty,
        };
        state = Promised(deal) + state;
        return deal.Times > 1 && deal.Stage != DealStage.IsOff ? $"{deal.Rounds}/{deal.Times} done. {state}" : state;
    }

    /// <summary>What was promised before the next Storm, and what of the pay is out; empty for any other deal.</summary>
    private static string Promised(DealView deal) => deal.PromisedBy is null || deal.Stage is DealStage.IsOff or DealStage.Fetches ? string.Empty
        : deal.Rest > 0 ? $"In advance, {deal.Rest} more follow once the Goods are there. "
        : deal.PromisedBy == deal.Other ? "Paid in part, the Goods are due before the Storm. " : "You were paid in part: due before the Storm. ";

    private static string OnTheWay(DealView deal) => deal.OnCarts > 0 ? $", {deal.OnCarts} on Carts" : string.Empty;

    /// <summary>Why a deal ended, for a list where nobody has to be named.</summary>
    private static string Why(DealEnd end) => end switch
    {
        DealEnd.GoodsMissing => "Goods were missing",
        DealEnd.NoCartCame => "no Cart got through",
        DealEnd.PlaceLost => "the Market Post is gone",
        DealEnd.SideOut => "a Side is out of the match",
        DealEnd.Robbed => "one robbed the other",
        DealEnd.PostRobbed => "the Market Post was robbed",
        DealEnd.Late => "the Storm came first",
        _ => "called off",
    };

    /// <param name="watched">For a Spectator: the Side it is read from.</param>
    public static string Of(LodgingView lodging, SideId? watched = null) => lodging.IsHost
        ? $"{Places(lodging.Places)} kept for people of {SideNames.Of(lodging.Other)}, {lodging.Used} taken"
        : watched is SideId guest ? $"{Places(lodging.Places)} for people of {SideNames.Of(guest)}, {lodging.Used} taken"
        : $"{Places(lodging.Places)} for your people with {SideNames.Of(lodging.Other)}, {lodging.Used} taken. Ring your bell and the nearest go there";

    private static string Places(int places) => places == 1 ? "1 place" : $"{places} places";

    /// <summary>What there is to know of another Side before one trades with it.</summary>
    public static string Of(PartnerView partner)
    {
        List<string> parts = [partner.HasMarketPost ? "Has a Market Post" : "Has no Market Post"];
        parts.Add(partner.Kept == 0 ? "no deals kept so far" : $"{partner.Kept} {(partner.Kept == 1 ? "deal" : "deals")} kept");
        if (partner.Broken > 0)
        {
            parts.Add($"{partner.Broken} broken by it");
        }

        if (partner.HasCrossed || partner.WasCrossed)
        {
            parts.Add(partner.HasCrossed ? "its fighters crossed your border first" : "your fighters crossed its border first");
        }

        return string.Join(", ", parts) + (partner.HasRobbed ? ". It robbed you lately" : string.Empty);
    }

    /// <summary>What became of an offer or a deal, for the Side the news are for; empty when it knows already.</summary>
    public static string News(TickEvent news) => news switch
    {
        OfferEnded ended => Ended(SideNames.Of(ended.Other), ended.End),
        DealEnded ended => Ended(ended),
        _ => string.Empty,
    };

    private static string Ended(string other, OfferEnd end) => end switch
    {
        OfferEnd.Accepted => $"{other} said yes to your offer",
        OfferEnd.Refused => $"{other} said no to your offer",
        OfferEnd.Lapsed => $"The offer between you and {other} is over: nobody answered in time",
        OfferEnd.CannotBeKept => $"The offer between you and {other} is off: it can't be kept any more",
        OfferEnd.StormBegan => $"The offer between you and {other} is off: the Storm is here",
        OfferEnd.Muted => $"{other} takes no offers from you any more",
        _ => string.Empty,
    };

    private static string Ended(DealEnded ended)
    {
        string other = SideNames.Of(ended.Other);
        string by = ended.By == ended.Side ? "you" : ended.By is SideId side ? SideNames.Of(side) : "somebody";
        return ended.End == DealEnd.Kept ? $"The deal with {other} is done"
            : $"The deal with {other} is off: " + ended.End switch
            {
                DealEnd.CalledOff => $"{by} called it off",
                DealEnd.GoodsMissing => $"{by} didn't have the Goods in time",
                DealEnd.NoCartCame => "no Cart got through in time",
                DealEnd.PlaceLost => "the building it needs is gone",
                DealEnd.SideOut => "a Side is out of the match",
                DealEnd.Robbed => $"{by} robbed the other",
                DealEnd.PostRobbed => $"{by} robbed the Market Post",
                DealEnd.Late => $"the Storm is here, and {by} broke the promise",
                _ => "it can't be kept",
            };
    }
}
