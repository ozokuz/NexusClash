using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cards on the pace of buildings and on the paperwork of a Side. The first part is the one place that says whether a card closes a building and how fast it works under one (<see cref="StopOn"/>, <see cref="CardFactorOf"/>):
/// what protects a building from being closed belongs there, and then its insurance (<see cref="PayInsurances"/>) knows of it too.
/// </summary>
public sealed partial class Match
{
    /// <summary>The card that stops all work in <paramref name="building"/> now; null when none does, and for one that runs without the people such a card stops.</summary>
    internal CardInPlay? StopOn(BuildingState building) => CardOn<StopWork>(building) is CardInPlay stop && !RunsByItself(building) ? stop : null;

    /// <summary>How fast <paramref name="building"/> works under the cards on it, on its Side and on the whole world, as a share of its own speed. Several are multiplied.</summary>
    private float CardFactorOf(BuildingState building)
    {
        float factor = WorldFactorOf(building);
        foreach (CardInPlay card in _cards)
        {
            bool isMeant = card.Target.Building == building.Id || (card.Target.Side is SideId side && OwnerOf(side) == OwnerOf(building.Side));
            if (isMeant && CardRecordOf(card.Card).EffectOf<ChangeSpeed>() is ChangeSpeed speed)
            {
                factor *= card.WorksAt(_tick) ? speed.PerMille / 1000f : card.EndsAt <= _tick ? speed.AfterPerMille / 1000f : 1f;
            }
        }

        return factor;
    }

    /// <summary>True while a card closes <paramref name="building"/>, whoever's.</summary>
    private bool IsClosedByCard(BuildingState building) => StopOn(building) != null || CardFactorOf(building) <= 0f;

    /// <summary>True when a rival's card that was announced, or a shock that began, in tick <paramref name="since"/> or later closes <paramref name="building"/>, which would be open without it.</summary>
    private bool WasClosedSince(BuildingState building, long since) => IsOpen(building)
        && (StopOn(building) is CardInPlay stop ? stop.StartsAt - TicksOf(CardRecordOf(stop.Card).NoticeSeconds) >= since && CardRecordOf(stop.Card).Target == CardTargetKind.RivalBuilding
            : WorldFactorOf(building) <= 0f && _cards.Exists(card => card.Target == default && card.StartsAt >= since && card.WorksAt(_tick)));

    /// <summary>Pays every Side that is insured for the first of its buildings that somebody else closed, by building id, which ends the insurance.</summary>
    private void PayInsurances()
    {
        foreach (CardInPlay card in _cards.ToArray())
        {
            if (!card.WorksAt(_tick) || card.Target.Side is not SideId side || CardRecordOf(card.Card).EffectOf<InsureClosings>() is not InsureClosings insurance
                || _buildings.Find(building => building.IsAlive && building.Side != SideId.Neutral && OwnerOf(building.Side) == side && WasClosedSince(building, card.StartsAt)) is not BuildingState closed)
            {
                continue;
            }

            var paid = Credits.Of(insurance.Credits);
            BooksOf(side)!.Receive(paid);
            _tickEvents.Add(new ClosingInsured(_tick, side, closed.Position, closed.Id, card.Card, paid));
            EndCard(card.Id);
        }
    }

    /// <summary>Takes one of the Schemes that the Side of <paramref name="card"/> holds, or has whoever played it pay for the trouble when there is none.</summary>
    private void SearchPocket(CardInPlay card, TakeHeldScheme rule)
    {
        SideId side = card.Target.Side!.Value;
        if (IsOutOfPlay(side))
        {
            return;
        }

        List<HeldScheme> pocket = _backMarket!.PocketOf(side);
        if (pocket.Count == 0)
        {
            SideId sender = _schemeHits.Find(hit => hit.Id == card.Id)!.Sender;
            if (!IsOutOfPlay(sender))
            {
                PassCreditsUnseen(BooksOf(sender)!, BooksOf(side)!, Credits.Of(rule.NoneCredits));
            }

            _ticker!.Add(new PocketSearched(card.StartsAt, side, null));
            return;
        }

        HeldScheme taken = pocket[EventRandom.Next(0, pocket.Count)];
        pocket.Remove(taken);
        BooksOf(side)!.ShowSoon(taken.Paid, last: pocket.Count == 0);
        _ticker!.Add(new PocketSearched(card.StartsAt, side, taken.Scheme));
    }

    /// <summary>True while nobody can trade in the Shares of <paramref name="side"/>.</summary>
    internal bool IsShareTradeClosed(SideId side) => CardOn<CloseShareTrade>(side) != null;

    /// <summary>Has every Final Call on a Side whose Shares nobody can trade stand still for this tick.</summary>
    private void HoldFinalCalls()
    {
        for (int i = 0; i < _finalCalls.Count; i++)
        {
            if (IsShareTradeClosed(_finalCalls[i].Side))
            {
                _finalCalls[i] = _finalCalls[i] with { EndsAt = _finalCalls[i].EndsAt + 1 };
            }
        }
    }
}
