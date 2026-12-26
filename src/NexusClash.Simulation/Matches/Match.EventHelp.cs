using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Map events that no Side can answer alone ask for help with an offer card (ADR 0034, ADR 0044). The card comes from nobody, and a yes is a promise that everybody hears; two Sides can also put the promise into an offer
/// of their own, against Goods. Whoever promised and gave no help by the Close loses Renown.
/// </summary>
public sealed partial class Match
{
    /// <summary>The event <paramref name="id"/> when it still needs help.</summary>
    private MapEventRun? AskerOf(EntityId id)
    {
        foreach (MapEventRun? run in new[] { _event, _leftOpen })
        {
            if (run is { Contest: IAsksForHelp { NeedsHelp: true } } && run.Id == id)
            {
                return run;
            }
        }

        return null;
    }

    /// <summary>The event <paramref name="id"/> while its contest is on; null when it isn't.</summary>
    internal MapEventRun? EventOf(EntityId id) => _event is { Contest: not null } open && open.Id == id ? open : _leftOpen?.Id == id ? _leftOpen : null;

    /// <summary>Where somebody of <paramref name="side"/> would help most at <paramref name="run"/>; null when nobody is needed.</summary>
    internal int? SpotForHelp(MapEventRun run, SideId side) => run.Contest is IAsksForHelp asker ? Hosted(run, () => asker.SpotFor(this, side)) : null;

    /// <summary>Asks every Side, at the Call of <paramref name="run"/>.</summary>
    private void AskForHelp(MapEventRun run)
    {
        if (_offers is not OfferBook book || run.Contest is not IAsksForHelp { NeedsHelp: true })
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            if (!IsOutOfPlay(side) && !IsBranch(side))
            {
                OfferCard card = new(AllocateId(), null, new OfferTerms(side, [], [OfferItem.HelpAt(run.Id)]), run.CloseAt);
                book.Cards.Add(card);
                _tickEvents.Add(new OfferMade(_tick, side, HqPlaceOf(side), card.Id, null));
            }
        }
    }

    private OrderRejection AcceptEvent(OfferBook book, OfferCard card, SideId side)
    {
        OrderRejection rejection = CheckHelp(side, card.Terms.Asks);
        if (rejection == OrderRejection.None)
        {
            PromiseHelp(side, OfferTerms.HelpIn(card.Terms.Asks)!.Value);
            EndOffer(book, card, OfferEnd.Accepted);
        }

        return rejection;
    }

    /// <summary>Both sides of an offer between Sides that promises help.</summary>
    private void TakePromises(SideId from, OfferTerms terms)
    {
        foreach ((SideId giver, ValueList<OfferItem> items) in new[] { (from, terms.Gives), (terms.To, terms.Asks) })
        {
            if (OfferTerms.HelpIn(items) is EntityId mapEvent)
            {
                PromiseHelp(giver, mapEvent);
            }
        }
    }

    /// <summary>What becomes of an offer about help: it is over when the event needs none any more.</summary>
    private OfferEnd? HelpFate(OfferCard card) =>
        (OfferTerms.HelpIn(card.Terms.Gives) ?? OfferTerms.HelpIn(card.Terms.Asks)) is EntityId mapEvent && AskerOf(mapEvent) == null ? OfferEnd.CannotBeKept : null;

    /// <summary>Why <paramref name="giver"/> can't promise the help that is among <paramref name="items"/>; none when it can, or when there is none.</summary>
    private OrderRejection CheckHelp(SideId giver, ValueList<OfferItem> items) =>
        OfferTerms.HelpIn(items) is not EntityId mapEvent ? OrderRejection.None
        : AskerOf(mapEvent)?.Contest is not IAsksForHelp asker ? OrderRejection.EventNotOpen : asker.HasPromised(giver) ? OrderRejection.AlreadySet : OrderRejection.None;

    private void PromiseHelp(SideId giver, EntityId mapEvent)
    {
        if (AskerOf(mapEvent) is { Contest: IAsksForHelp asker } run)
        {
            Hosted(run, () => asker.Promise(giver));
        }
    }

    /// <summary>What a promise is worth: whoever didn't keep it by the Close of <paramref name="run"/> pays in Renown, once.</summary>
    private void SettlePromises(MapEventRun run)
    {
        if (run.Contest is IAsksForHelp asker)
        {
            Hosted(run, () => asker.Settle(this, EventRules!.Open!.BrokenPledgeRenown));
        }
    }
}
