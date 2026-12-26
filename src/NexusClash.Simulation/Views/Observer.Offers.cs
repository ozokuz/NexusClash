using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>Offers, deals and lodgings, for the two Sides each is between.</summary>
public static partial class Observer
{
    private static OffersView? OffersViewOf(Match match, SideId side)
    {
        if (match.Dealings is not OfferBook book)
        {
            return null;
        }

        List<OfferCardView> open = [];
        foreach (OfferCard card in book.Cards)
        {
            if (card.From == side || card.Terms.To == side)
            {
                open.Add(new OfferCardView(card.Id, card.From, card.Terms, TickRate.SecondsOf((int)(card.EndsAt - match.Tick)), match.DriverOf(card)) { Advance = card is { From: SideId from, Terms.IsPromise: true } && OfferTerms.GoodOf(card.Terms.Asks) is GoodAmount pay ? match.AdvanceOf(from, pay) : 0, Port = card.From is SideId maker ? SideOfPort(match, match.PortFor(maker, card.Terms)) : null });
            }
        }

        List<DealView> deals = [];
        foreach (DealState deal in book.Deals)
        {
            // Over, and nothing left of it but Carts on their way home: nobody has to know of that.
            if ((deal.IsAtPort ? deal.Driver == side : deal.Has(side)) && deal is { End: null } or { Bought: > 0 } or { ToReturn: > 0 })
            {
                deals.Add(DealViewOf(match, deal, side));
            }
        }

        List<LodgingView> lodgings = [];
        foreach (LodgingState lodging in book.Lodgings)
        {
            if (!lodging.IsOver && (lodging.Host == side || lodging.Guest == side))
            {
                List<EntityId> rooms = lodging.Rooms.ConvertAll(room => room.Building);
                int used = 0;
                List<LodgerView> lodgers = [];
                foreach (EntityId room in rooms)
                {
                    used += match.CountShelteredIn(room, lodging.Guest);
                    foreach (UnitState unit in lodging.Guest == side ? match.UnitsInsideOf(room) : [])
                    {
                        if (unit.Side == side)
                        {
                            lodgers.Add(new LodgerView(room, InsideUnitView.Of(match, unit)));
                        }
                    }
                }

                lodgings.Add(new LodgingView(lodging.Id, lodging.OtherThan(side), lodging.Host == side, lodging.Places, used, [.. rooms]) { Lodgers = [.. lodgers], CanCallOff = match.CanCallOff(side, lodging.Id) == Orders.OrderRejection.None });
            }
        }

        List<PartnerView> partners = [];
        foreach (SideId other in MatchFormats.Sides(match.Settings.Format))
        {
            if (other != side && !match.IsOutOfPlay(other) && !match.IsBranch(other))
            {
                SideTies ties = book.Of(side, other);
                partners.Add(new PartnerView(other, match.HasMarketPost(other), ties.IsMuted, ties.Kept, ties.Broken, match.BearsGrudge(side, other)) { Distrusts = match.Distrusts(other, side), HasCrossed = ties.HasCrossed, Port = SideOfPort(match, match.PortFor(side, other)), CommonPort = SideOfPort(match, match.PortBetween(side, other)), WasCrossed = book.Of(other, side).HasCrossed });
            }
        }

        return new OffersView([.. open], [.. deals], [.. lodgings], [.. partners]) { HasMarketPost = match.HasMarketPost(side), AdvancePercent = match.AdvancePercentOf(side) };
    }

    private static SideId? SideOfPort(Match match, Statecraft.PortState? port) => port == null ? null : match.GetBuilding(port.Building).Side;

    private static ValueList<SideId> GuestsAt(Match match, BuildingState building)
    {
        SortedSet<SideId> guests = [];
        foreach (DealState deal in match.Dealings?.Deals ?? [])
        {
            if (deal.Place == building.Id && deal.Fetches != null)
            {
                guests.Add(deal.Driver);
            }
        }

        return guests.Count == 0 ? [] : [.. guests];
    }

    private static DealView DealViewOf(Match match, DealState deal, SideId side)
    {
        Vector3 place = match.TryGetBuilding(deal.Place, out BuildingState building) ? building.Position : default;
        DealStage stage = deal.End != null ? DealStage.IsOff : !deal.TakesMore ? DealStage.Fetches : deal.IsReady ? DealStage.Brings : DealStage.SetsOut;
        int onCarts = 0;
        foreach (CartState cart in match.CartsOn(deal))
        {
            onCarts += cart.Amount;
        }

        return new DealView(
            deal.Id, deal.OtherThan(side), deal.Driver == side, deal.Place, place, deal.Brings, deal.Fetches, deal.Times, deal.Rounds, deal.Risk,
            stage, deal.Brought + deal.Forgiven, deal.Bought + deal.ToReturn, deal.Owed, TickRate.SecondsOf(deal.Patience), deal.End)
        {
            OnCarts = onCarts,
            HoldsGoods = match.HoldsGuestGoods(deal),
            CanCallOff = match.CanCallOff(side, deal.Id) == Orders.OrderRejection.None,
            PromisedBy = deal.PromisedBy,
            Rest = deal.Rest,
            Port = deal.IsAtPort && match.TryGetBuilding(deal.Place, out BuildingState port) ? port.Side : null,
        };
    }

    /// <summary>The deal that <paramref name="cart"/> is on the road for, when that is any of the viewer's business.</summary>
    private static EntityId DealOf(Match match, CartState cart, SideId? viewer) =>
        match.Dealings?.DealOf(cart.Line) is DealState deal && (IsTeam(match, viewer, deal.Driver) || IsTeam(match, viewer, deal.Host)) ? deal.Id : EntityId.None;
}
