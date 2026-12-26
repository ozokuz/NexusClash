using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who owns which Patent, and licences for them. A Patent works for its owner as a card on its Side (Match.SideCards.cs), and a licence is the same card on a rival's, so a rule that
/// a Patent changes never asks whose it is. A licence is for one rival at a time, costs Credits as it is taken and again and again after that, and ends when it isn't paid,
/// when either is bought, and, once what was paid for is over, when either wants it to. The Credits only change hands.
/// </summary>
public sealed partial class Match
{
    /// <summary>True for a card that is a Patent, which works in the open.</summary>
    internal bool IsPatent(DefinitionId card) => PatentRules?.Find(card) != null;

    private void GivePatent(AuctionHouse house, DefinitionId patent, SideId owner) =>
        house.MutablePatents.Add(new PatentHolding(patent, owner, PlayFor(patent, owner)));

    /// <summary>Gives <paramref name="owner"/> the Patent <paramref name="patent"/> as if it had won it for nothing, to stage a match.</summary>
    public void GivePatent(DefinitionId patent, SideId owner)
    {
        if (!IsPatent(patent) || _auctionHouse is not AuctionHouse house || house.MutablePatents.Exists(held => held.Patent == patent))
        {
            throw new System.ArgumentException($"The Auction House has no Patent \"{patent}\" to give.");
        }

        if (house.Current?.Patent == patent)
        {
            throw new System.InvalidOperationException($"Patent \"{patent}\" is under the hammer.");
        }

        GivePatent(house, patent, owner);
        for (int i = 0; i < house.Upcoming.Count; i++)
        {
            house.MutableUpcoming[i] = house.Upcoming[i].Patent == patent ? house.Upcoming[i] with { Patent = null } : house.Upcoming[i];
        }

        AnnounceLots(house);
    }

    /// <param name="before">The card it takes the place of, which hands on what its owner named and chose.</param>
    private EntityId PlayFor(DefinitionId patent, SideId side, CardInPlay? before = null)
    {
        EntityId card = PutInPlay(PatentRules!.Find(patent)!, new CardTarget(Side: side)).Id;
        if (before != null)
        {
            _cards[^1] = _cards[^1] with { Named = before.Named, NextNamingAt = before.NextNamingAt, Chosen = before.Chosen };
        }

        SendIdleWorkersBack(side);
        return card;
    }

    private OrderOutcome SubmitPatentOrder(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = _auctionHouse is not AuctionHouse house || order.Definition is not DefinitionId patent ? OrderRejection.InvalidOrder
            : order.Kind switch
            {
                MatchOrderKind.OfferLicence => OfferLicence(house, issuer, patent, order.Receiver, order.Price),
                MatchOrderKind.TakeLicence => TakeLicence(house, issuer, patent, order.Price),
                MatchOrderKind.EndLicence => EndLicence(house, issuer, patent),
                _ => OrderRejection.InvalidOrder,
            };
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    /// <summary>A new offer takes the place of the last one.</summary>
    private OrderRejection OfferLicence(AuctionHouse house, SideId owner, DefinitionId patent, SideId to, Credits each)
    {
        int index = house.MutablePatents.FindIndex(held => held.Patent == patent && held.Owner == owner);
        if (index < 0)
        {
            return OrderRejection.NotYourPatent;
        }

        if (house.Patents[index].Licence != null)
        {
            return OrderRejection.PatentLicensed;
        }

        if (!Contains(_sides, to) || AreAllies(owner, to) || IsBranch(to) || IsOutOfPlay(to))
        {
            return OrderRejection.LicenceForRivalsOnly;
        }

        if (each <= default(Credits))
        {
            return OrderRejection.InvalidOrder;
        }

        if (each > Credits.Of(PatentRules!.MostLicenceCredits))
        {
            return OrderRejection.LicenceTooDear;
        }

        house.MutablePatents[index] = house.Patents[index] with { Offer = new LicenceOffer(to, each) };
        return OrderRejection.None;
    }

    /// <summary><paramref name="side"/> takes the licence it was offered at the price it saw and pays for the first time.</summary>
    private OrderRejection TakeLicence(AuctionHouse house, SideId side, DefinitionId patent, Credits each)
    {
        int index = house.MutablePatents.FindIndex(held => held.Patent == patent && held.Offer?.To == side);
        if (index < 0)
        {
            return OrderRejection.LicenceGone;
        }

        PatentHolding held = house.Patents[index];
        if (held.Offer!.Value.Each != each)
        {
            return OrderRejection.PriceChanged;
        }

        OrderRejection rejection = Pay(side, each);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        BooksOf(held.Owner)!.Receive(each);
        house.MutablePatents[index] = held with { Offer = null, Licence = new Licence(side, PlayFor(patent, side), each, _tick + TicksOf(PatentRules!.LicenceSeconds)) };
        _ticker!.Add(new PatentLicensed(_tick, held.Owner, side, patent, each));
        return OrderRejection.None;
    }

    /// <summary>The owner or the licensee has the licence end when it would be paid again, or the owner takes an offer back, or the one it is for turns it down.</summary>
    private OrderRejection EndLicence(AuctionHouse house, SideId side, DefinitionId patent)
    {
        int index = house.MutablePatents.FindIndex(held => held.Patent == patent && (held.Owner == side || held.Offer?.To == side || held.Licence?.Side == side));
        if (index < 0 || house.Patents[index] is { Offer: null, Licence: null })
        {
            return OrderRejection.LicenceGone;
        }

        PatentHolding held = house.Patents[index];
        if (held.Licence is not Licence licence)
        {
            house.MutablePatents[index] = held with { Offer = null };
            return OrderRejection.None;
        }

        if (licence.IsEnding)
        {
            return OrderRejection.AlreadySet;
        }

        house.MutablePatents[index] = held with { Licence = licence with { IsEnding = true } };
        return OrderRejection.None;
    }

    private void EndLicenceAt(AuctionHouse house, int index)
    {
        PatentHolding held = house.Patents[index];
        if (held.Licence is Licence licence)
        {
            EndCard(licence.Card);
        }

        house.MutablePatents[index] = held with { Offer = null, Licence = null };
    }

    /// <summary>Whoever has a licence pays for it when it is due, on Debt if it must; one that would go past its limit loses it, as does one of which either wants no more.</summary>
    private void TickLicences()
    {
        if (_auctionHouse is not AuctionHouse house || _outcome.IsOver)
        {
            return;
        }

        for (int i = 0; i < house.Patents.Count; i++)
        {
            PatentHolding held = house.Patents[i];
            if (held.Licence is not Licence licence || _tick < licence.NextPaymentAt)
            {
                continue;
            }

            if (!licence.IsEnding && Pay(licence.Side, licence.Each) == OrderRejection.None)
            {
                BooksOf(held.Owner)!.Receive(licence.Each);
                house.MutablePatents[i] = held with { Licence = licence with { NextPaymentAt = licence.NextPaymentAt + TicksOf(PatentRules!.LicenceSeconds) } };
            }
            else
            {
                EndLicenceAt(house, i);
            }
        }
    }

    /// <summary>Licences of and to a Side of <paramref name="group"/>, and offers of them, end before it changes hands.</summary>
    private void EndLicencesOf(List<SideId> group)
    {
        for (int i = 0; _auctionHouse is AuctionHouse house && i < house.Patents.Count; i++)
        {
            PatentHolding held = house.Patents[i];
            if (group.Contains(held.Owner) || (held.Offer is LicenceOffer offer && group.Contains(offer.To)) || (held.Licence is Licence licence && group.Contains(licence.Side)))
            {
                EndLicenceAt(house, i);
            }
        }
    }

    /// <summary>The Patents of bought <paramref name="side"/> go to <paramref name="buyer"/>, for which they work from now on.</summary>
    private void PassPatents(SideId side, SideId buyer)
    {
        for (int i = 0; _auctionHouse is AuctionHouse house && i < house.Patents.Count; i++)
        {
            PatentHolding held = house.Patents[i];
            if (held.Owner == side)
            {
                CardInPlay? before = _cards.Find(card => card.Id == held.Card);
                EndCard(held.Card);
                house.MutablePatents[i] = held with { Owner = buyer, Card = PlayFor(held.Patent, buyer, before) };
            }
        }
    }

    /// <summary>What <paramref name="side"/> had going at the Auction House ends as it leaves the match: nobody has its Patents then, and they may be sold again.</summary>
    private void LeaveAuctionHouse(SideId side)
    {
        if (_auctionHouse is not AuctionHouse house)
        {
            return;
        }

        List<SideId> gone = [side];
        DropBidOf(gone);
        EndLicencesOf(gone);
        foreach (PatentHolding held in house.Patents)
        {
            if (held.Owner == side)
            {
                EndCard(held.Card);
            }
        }

        if (house.MutablePatents.RemoveAll(held => held.Owner == side) > 0)
        {
            AnnounceLots(house);
        }
    }

    /// <summary>The Auction House. Nothing at all in a mode without one.</summary>
    private void WalkPatents(IStateWalker walker) => _auctionHouse?.Walk(walker);
}
