using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Deals of two Sides at the port of a third (Match.Ports.cs). Both drive, so there are two <see cref="DealState"/>s, each the other's <see cref="DealState.Twin"/>: what one brings is what the
/// other fetches. Both parts change hands at once when both are there, less what stays with the port. They end together, and both Sides hear of it once.
/// </summary>
public sealed partial class Match
{
    /// <summary>The port of a third Side, of <paramref name="host"/> when that is given, to which roads lead from both, the one with the least way for both together; null for none.</summary>
    internal PortState? PortBetween(SideId side, SideId other, SideId? host = null)
    {
        PortState? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (PortState port in _ports)
        {
            BuildingState post = _buildingsById[port.Building];
            if (post.Side == side || post.Side == other || (host != null && post.Side != host) || !IsOpenForDeals(post.Id))
            {
                continue;
            }

            float distance = Vector3.Distance(HqPlaceOf(side), post.Position) + Vector3.Distance(HqPlaceOf(other), post.Position);
            if (distance < closest && HasRoadTo(side, post.Id) && HasRoadTo(other, post.Id))
            {
                (nearest, closest) = (port, distance);
            }
        }

        return nearest;
    }

    /// <summary>
    /// The port where <paramref name="from"/> and whoever its offer goes to would trade on <paramref name="terms"/>; null when they don't need one, or there is none for both. They need one when
    /// the offer names it or neither has a Market Post that a road leads to, and only Goods for Goods at once are traded there.
    /// </summary>
    internal PortState? PortFor(SideId from, OfferTerms terms) =>
        _ports.Count == 0 || !CanMeetAtPort(terms) ? null
        : terms.Port is SideId host ? PortBetween(from, terms.To, host)
        : PortFor(from, terms.To, RoutePlanOf(from, terms));

    private static bool CanMeetAtPort(OfferTerms terms) =>
        !terms.IsPromise && OfferTerms.PlacesIn(terms.Gives) + OfferTerms.PlacesIn(terms.Asks) == 0 && OfferTerms.GoodOf(terms.Gives) != null && OfferTerms.GoodOf(terms.Asks) != null;

    /// <summary>As above for any Goods for Goods between <paramref name="side"/> and <paramref name="other"/>, for whoever thinks about an offer.</summary>
    internal PortState? PortFor(SideId side, SideId other) => _ports.Count == 0 ? null
        : PortFor(side, other, HasMarketPost(other) ? (side, NearestPlaceFor(side, other, forTrade: true)) : HasMarketPost(side) ? (other, NearestPlaceFor(other, side, forTrade: true)) : null);

    private PortState? PortFor(SideId side, SideId other, (SideId Driver, EntityId Place)? usual) =>
        usual is (SideId driver, EntityId place) && HasRoadTo(driver, place) ? null : PortBetween(side, other);

    private void BeginPortDeals(OfferBook book, PortState port, SideId from, OfferTerms terms)
    {
        GoodAmount gives = OfferTerms.GoodOf(terms.Gives)!.Value;
        GoodAmount asks = OfferTerms.GoodOf(terms.Asks)!.Value;
        DealState first = new(AllocateId(), from, terms.To, port.Building, gives, asks, terms.Times, terms.Risk, PatienceTicks);
        DealState second = new(AllocateId(), terms.To, from, port.Building, asks, gives, terms.Times, terms.Risk, PatienceTicks);
        (first.Twin, second.Twin) = (second.Id, first.Id);
        book.Deals.Add(first);
        book.Deals.Add(second);
    }

    /// <summary>One look at one of the two; the first of them has both parts change hands.</summary>
    private void TickPortDeal(OfferBook book, DealState deal, bool isPaused)
    {
        DealState? twin = book.DealOf(deal.Twin);
        if (twin is { TakesMore: true } && deal.TakesMore && deal.Id.Value < twin.Id.Value && IsAllThere(deal) && IsAllThere(twin) && PortAt(deal.Place) is PortState port)
        {
            ChangeHandsAtPort(port, deal, twin);
            Progress(book, deal);
            Progress(book, twin);
        }

        deal.Patience -= isPaused ? 0 : OfferLookTicks;
        if (!deal.TakesMore && ((deal.Bought == 0 && !HasLoadUnderWay(deal)) || deal.Patience <= 0))
        {
            EndDeal(book, deal, DealEnd.Kept, null);
        }
        else if (deal.Patience <= 0)
        {
            SideId? late = twin == null || IsAllThere(deal) == IsAllThere(twin) ? null : IsAllThere(deal) ? twin.Driver : deal.Driver;
            DealState lacking = late == twin?.Driver ? twin! : deal;
            bool hadNone = Goods.Available(lacking.Driver, GoodsContext.SideWide, lacking.Brings.Good) == 0 && !HasLoadUnderWay(lacking);
            CallOff(book, deal, hadNone && late != null ? DealEnd.GoodsMissing : DealEnd.NoCartCame, late);
        }
    }

    private static bool IsAllThere(DealState deal) => deal.Brought + deal.Forgiven >= deal.Brings.Amount;

    private void ChangeHandsAtPort(PortState port, DealState first, DealState second)
    {
        int percent = EffectOfMode<OpenPorts>()!.KeepsPercent;
        foreach ((DealState giver, DealState taker) in new[] { (first, second), (second, first) })
        {
            // Small loads count together, so that nobody trades past the port in single pieces.
            port.Counted += giver.Brought * percent;
            int stays = SimMath.Min(giver.Brought, port.Counted / 100);
            port.Counted -= stays * 100;
            _stores!.HandOver(port.Building, StoreRole.Guests, StoreRole.OutTray, giver.Brings.Good, stays);
            taker.Bought += giver.Brought - stays;
            NoteTraded(giver.Driver, giver.Brings.Good);
        }

        foreach (DealState deal in new[] { first, second })
        {
            (deal.Brought, deal.Forgiven) = (0, 0);
            deal.Rounds++;
        }
    }

    /// <summary>True for the second of two deals at a port to end: both Sides heard of it with the first.</summary>
    private static bool IsToldAlready(OfferBook book, DealState deal) => deal.IsAtPort && book.DealOf(deal.Twin) is not { End: null };
}
