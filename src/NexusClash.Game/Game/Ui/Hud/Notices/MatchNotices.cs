using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Cards;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>
/// Reads the notices of a match out of what its view tells the player or Spectator, so nothing is in a notice that isn't in a panel. This part has buyouts and the deals; what goes on
/// on the Map and what a colony worries about are in the others. A Spectator reads the same with names in place of "you", but only what one of their panels or the Map shows as well, and can act on nothing.
/// </summary>
/// <param name="isListed">Whether the list of what affects the player's buildings has a card, and so whether the player may read of it. It leaves out what is still to be found.</param>
public sealed partial class MatchNotices(Func<EntityId, bool> isListed)
{
    /// <summary>An auction runs for less than a minute and longer with each bid, so it is loud only at the very end.</summary>
    private const float AuctionLoudSeconds = 6f;

    /// <summary>How long before the next auction its notice comes.</summary>
    private const float NextAuctionSeconds = 45f;

    /// <summary>For how long a new Scheme on the stall is news.</summary>
    private const float StallNewsSeconds = 25f;

    /// <summary>The Schemes on the stall with when they came; null before the first look, when none of them is new.</summary>
    private Dictionary<EntityId, long>? _stall;

    private long _lookedAt;

    public IReadOnlyList<Notice> Of(MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (match.HasMatchEnded || match.LastView is not MatchView view)
        {
            return [];
        }

        SideId? reader = match.ControlledSeat is SideId seat && view.SideOf(seat) is not { IsDefeated: true } ? seat : null;
        return
        [
            .. Buyouts(match, view, reader), .. Auctions(match, view, reader), .. Contracts(match, view, reader), .. Forecasts(view, reader), .. Schemes(match, view), .. Stall(view),
            .. Events(view, reader), .. Falls(match, view, reader), .. Glades(match, view, reader), .. Offers(match, view, reader),
            .. Weather(match, view, reader), .. Air(match, view), .. Standstills(match, view), .. Votes(match, view, reader), .. Walkouts(match, view, reader), .. WaitingDeals(match, view, reader),
        ];
    }

    private static IEnumerable<Notice> Buyouts(MatchController match, MatchView view, SideId? reader)
    {
        if (view.Buyouts is not BuyoutsView buyouts)
        {
            yield break;
        }

        foreach (FinalCall call in buyouts.FinalCalls)
        {
            bool isOwn = reader != null && match.Controls(call.Side);
            yield return new Notice($"call {call.Side} {call.Buyer}", HudPanelTable.Rivals, $"{BuyoutText.Offer(call.Buyer, call.Side, reader)}{(isOwn ? ": take a Share" : string.Empty)}")
            {
                SecondsLeft = Left(call.EndsAt, view),
                IsDeadline = true,
                // Anybody can stop it, but only whoever is bought has to.
                CanAct = isOwn,
                LoudSeconds = float.MaxValue,
            };
        }

        if (buyouts.ClosingBellTick - view.Tick is >= 0 and long left && left <= BuyoutNotice.NoticeTicksOf(match))
        {
            yield return new Notice("bell", HudPanelTable.Rivals, "Closing Bell: the highest Worth wins") { SecondsLeft = Left(buyouts.ClosingBellTick, view), IsDeadline = true, CanAct = reader != null };
        }
    }

    private static IEnumerable<Notice> Auctions(MatchController match, MatchView view, SideId? reader)
    {
        if (view.AuctionHouse is not AuctionHouseView house)
        {
            yield break;
        }

        if (house.Current is AuctionView auction)
        {
            yield return new Notice($"auction {auction.Id}", HudPanelTable.Deals, AuctionText.Current(auction, reader))
            {
                Icon = IconOf(auction.Patent),
                SecondsLeft = auction.SecondsLeft,
                IsDeadline = true,
                CanAct = AuctionBar.BidIn(match) != null,
                LoudSeconds = AuctionLoudSeconds,
            };
        }
        else if (house.Upcoming.Count > 0 && house.Upcoming[0].SecondsToOpen <= NextAuctionSeconds)
        {
            yield return new Notice($"next auction {house.Upcoming.Count}", HudPanelTable.Deals, $"Auction: {string.Join(" and ", AuctionText.AtNextTime(house.Upcoming).Select(lot => AuctionText.Lot(lot.Kind, lot.Patent)))}")
            {
                Icon = IconOf(house.Upcoming[0].Patent),
                SecondsLeft = house.Upcoming[0].SecondsToOpen,
                IsComing = true,
            };
        }

        foreach (PatentView patent in house.Patents)
        {
            if (patent.Offer is LicenceOffer offer && offer.To == reader)
            {
                yield return new Notice($"licence {patent.Patent} {patent.Owner}", HudPanelTable.Deals, $"{SideNames.Of(patent.Owner)} offers a licence: {MatchConfig.GetCardDisplayName(patent.Patent)}")
                {
                    Icon = IconOf(patent.Patent),
                    CanAct = true,
                    Target = new NoticeTarget.Licence(patent.Patent),
                };
            }
        }
    }

    private static IEnumerable<Notice> Contracts(MatchController match, MatchView view, SideId? reader)
    {
        if (view.Market is not MarketView market)
        {
            yield break;
        }

        MatchGoods goods = match.Config.Goods;
        foreach (Contract contract in market.Contracts.Where(contract => contract.Side != null && (reader == null || contract.Side == reader)))
        {
            yield return new Notice($"contract {contract.Id}", HudPanelTable.Deals,
                reader == null ? $"{SideNames.Of(contract.Side!.Value)} owes {contract.Amount} {goods.GetDisplayName(contract.Good)}" : $"Contract: {Have(view, reader, contract.Good, contract.Amount)} {goods.GetDisplayName(contract.Good)}")
            {
                Icon = match.Config.GetGoodDefinition(contract.Good)?.Icon,
                SecondsLeft = Left(contract.DueAt, view),
                IsDeadline = true,
                CanAct = reader != null,
            };
        }

        foreach ((SideId side, Loan loan) in view.Sides.Where(side => side.Broker?.Loan != null && (reader == null || side.Side == reader)).Select(side => (side.Side, side.Broker!.Loan!)))
        {
            yield return new Notice($"loan {side} {loan.DueAt}", HudPanelTable.Deals,
                reader == null ? $"{SideNames.Of(side)}'s loan: {loan.Amount} {goods.GetDisplayName(loan.Good)}" : $"Loan: {Have(view, reader, loan.Good, loan.Amount)} {goods.GetDisplayName(loan.Good)}")
            {
                Icon = match.Config.GetGoodDefinition(loan.Good)?.Icon,
                SecondsLeft = Left(loan.DueAt, view),
                IsDeadline = true,
                CanAct = reader != null,
            };
        }

        if (market.Trader is TraderVisit visit)
        {
            bool isHere = view.Tick >= visit.LandsAt;
            yield return new Notice($"trader {visit.Id} {isHere}", HudPanelTable.Deals, $"Trader {Deals.DealsText.Offer(visit, goods)}")
            {
                Icon = match.Config.GetGoodDefinition(visit.Good)?.Icon,
                SecondsLeft = Left(isHere ? visit.LeavesAt : visit.LandsAt, view),
                IsComing = !isHere,
                IsDeadline = true,
                CanAct = reader != null,
            };
        }

        // Who has one signed can't sign another.
        Contract[] open = [.. market.Contracts.Where(contract => contract.Side == null)];
        if (reader != null && open.Length > 0 && market.Contracts.All(contract => contract.Side != reader))
        {
            yield return new Notice($"contracts {open.Max(contract => contract.DueAt)}", HudPanelTable.Deals, open.Length == 1 ? "A contract to sign" : $"{open.Length} contracts to sign") { CanAct = true };
        }
    }

    private static IEnumerable<Notice> Forecasts(MatchView view, SideId? reader)
    {
        if (view.Shocks?.Forecast is ForecastView forecast && MatchConfig.FindShock(forecast.Shock) is ShockDefinition coming)
        {
            yield return new Notice($"forecast {forecast.Shock}", HudPanelTable.Forecasts, $"Forecast: {coming.DisplayName}{(forecast.IsHard is bool isHard ? $", {Shocks.ShockText.Strength(isHard)}" : string.Empty)}")
            {
                Icon = coming.Icon,
                SecondsLeft = forecast.HitsInSeconds,
                IsComing = true,
                IsDeadline = true,
                CanAct = reader != null,
            };
        }

        if (view.Shocks?.Current is ShockView current && MatchConfig.FindShock(current.Shock) is ShockDefinition here)
        {
            yield return new Notice($"shock {current.Shock}", HudPanelTable.Forecasts, $"{here.DisplayName}, {Shocks.ShockText.Strength(current.IsHard)}") { Icon = here.Icon, SecondsLeft = current.SecondsLeft };
        }
    }

    /// <summary>The Schemes at work that the reader may know of: those the Back Market's panel names, and those at the player's own buildings.</summary>
    private IEnumerable<Notice> Schemes(MatchController match, MatchView view)
    {
        foreach (CardView card in view.Cards)
        {
            if (MatchConfig.FindScheme(card.Card) == null || MatchConfig.FindCard(card.Card) is not CardDefinition definition || TextOf(match, view, card, definition) is not string text)
            {
                continue;
            }

            // The Back Market's panel has nothing of what is at a building or a stake. A Spectator, who has no list of effects, finds it there.
            NoticeTarget? place = isListed(card.Id) ? null : PlaceOf(view, card);
            yield return new Notice($"card {card.Id}", isListed(card.Id) ? HudPanelTable.Effects : place == null ? HudPanelTable.Schemes : null, text)
            {
                Target = place,
                Icon = definition.Icon,
                SecondsLeft = card.StartsInSeconds > 0f ? card.StartsInSeconds : card.SecondsLeft,
                IsComing = card.StartsInSeconds > 0f,
            };
        }
    }

    private static NoticeTarget? PlaceOf(MatchView view, CardView card) =>
        view.TryGetBuilding(card.Target.Building, out BuildingView building) ? new NoticeTarget.Place(building.Position.ToGodot(), building.Id)
        : view.Land?.Stakes.FirstOrDefault(stake => stake.Id == card.Target.Stake) is StakeView stake ? new NoticeTarget.Place(stake.Position.ToGodot())
        : null;

    private string? TextOf(MatchController match, MatchView view, CardView card, CardDefinition definition)
    {
        if (!card.Target.Building.IsNone)
        {
            return (match.ControlledSeat == null || isListed(card.Id)) && view.TryGetBuilding(card.Target.Building, out BuildingView at) ? SchemesText.Started(definition, at, match, isComing: card.StartsInSeconds > 0f) : null;
        }

        if (!card.Target.Stake.IsNone)
        {
            return (match.ControlledSeat == null || isListed(card.Id)) && view.Land?.Stakes.FirstOrDefault(stake => stake.Id == card.Target.Stake) is StakeView stake ? SchemesText.StartedAtStake(definition, stake.Side, match) : null;
        }

        return SchemesText.MayName(match, view, card) || (match.ControlledSeat != null && isListed(card.Id)) ? SchemesText.Name(definition, card, match.Config.Goods, SchemesText.ToldSender(match, view, card, definition)) : null;
    }

    /// <summary>One line for all that is new there, as the whole stall is filled at once.</summary>
    private IEnumerable<Notice> Stall(MatchView view)
    {
        if (view.BackMarket is not BackMarketView market)
        {
            yield break;
        }

        if (view.Tick < _lookedAt)
        {
            _stall = null;
        }

        _lookedAt = view.Tick;
        bool isFirst = _stall == null;
        Dictionary<EntityId, long> before = _stall ?? [];
        _stall = market.Slots.Where(slot => slot.Scheme != null).ToDictionary(slot => slot.Offer, slot => before.TryGetValue(slot.Offer, out long since) ? since : isFirst ? long.MinValue / 2 : view.Tick);
        StallSlotView[] fresh = [.. market.Slots.Where(slot => slot.Scheme != null && TickRate.SecondsOf(view.Tick - _stall[slot.Offer]) < StallNewsSeconds).OrderBy(slot => _stall[slot.Offer])];
        if (fresh is [.., StallSlotView newest])
        {
            string sold = fresh.Length > 1 ? $"{fresh.Length} new Schemes" : MatchConfig.GetCardDisplayName(newest.Scheme!.Value);
            yield return new Notice($"stall {newest.Offer}", HudPanelTable.Schemes, $"Back Market sells {sold}") { Icon = IconOf(newest.Scheme) };
        }
    }

    /// <summary>"12 of 24".</summary>
    private static string Have(MatchView view, SideId? reader, DefinitionId good, int amount) =>
        $"{Math.Min(amount, reader is SideId side ? view.SideOf(side)?.Goods?[good] ?? 0 : 0)} of {amount}";

    private static float Left(long at, MatchView view) => Math.Max(0f, TickRate.SecondsOf(at - view.Tick));

    private static Godot.Texture2D? IconOf(DefinitionId? card) => card is DefinitionId id ? MatchConfig.FindCard(id)?.Icon : null;
}
