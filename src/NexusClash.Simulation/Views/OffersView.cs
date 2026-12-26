using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;

namespace NexusClash.Simulation.Views;

/// <summary>What a Side has going with others. Only its own Seat and Spectators know it; of the other side it holds no more than the offer said and what lies at the Market Post for the deal.</summary>
/// <param name="Open">Offers nobody answered yet, those it made and those it got.</param>
/// <param name="Deals">Deals that run, and those that are off while its Goods or the other's still lie at the Market Post.</param>
/// <param name="Partners">Every other Side of the match, in Seat order.</param>
public sealed record OffersView(ValueList<OfferCardView> Open, ValueList<DealView> Deals, ValueList<LodgingView> Lodgings, ValueList<PartnerView> Partners)
{
    /// <summary>True while its Side has a Market Post that is open.</summary>
    public bool HasMarketPost { get; init; }

    /// <summary>How much of what its Side asks for its promise it gets at once, in percent; 0 while it can't promise anything.</summary>
    public int AdvancePercent { get; init; }

    /// <summary>Whose Carts would drive if <paramref name="side"/>, which this is the view of, made an offer on <paramref name="terms"/>; null when nobody's would. The match asks the same rule.</summary>
    public SideId? DriverOf(SideId side, OfferTerms terms) =>
        terms.DriverFrom(side, who => who == side ? HasMarketPost : System.Linq.Enumerable.Any(Partners, partner => partner.Side == who && partner.HasMarketPost));

    /// <summary>Why <paramref name="building"/> has to stand until guests are done with it; the match asks the same of its own state.</summary>
    public Orders.OrderRejection KeptForGuests(EntityId building)
    {
        foreach (DealView deal in Deals)
        {
            if (deal is { IsDriver: false, HoldsGoods: true } && deal.Place == building)
            {
                return Orders.OrderRejection.HoldsGuestGoods;
            }
        }

        foreach (LodgingView lodging in Lodgings)
        {
            foreach (EntityId room in lodging.IsHost ? lodging.Rooms : [])
            {
                if (room == building)
                {
                    return Orders.OrderRejection.HasGuests;
                }
            }
        }

        return Orders.OrderRejection.None;
    }
}

/// <summary>An open offer.</summary>
/// <param name="From">Who made it; null for an event.</param>
/// <param name="Driver">Whose Carts bring the Goods; null when there are none, or nobody has a Market Post.</param>
public sealed record OfferCardView(EntityId Id, SideId? From, OfferTerms Terms, float SecondsLeft, SideId? Driver)
{
    /// <summary>For a promise, how much of what it asks for has to be paid at once; 0 for any other offer.</summary>
    public int Advance { get; init; }

    /// <summary>Whose port the two would trade at, each with their own Carts; null when they don't need one.</summary>
    public SideId? Port { get; init; }
}

/// <summary>What a deal waits for. Sent over LAN: append only.</summary>
public enum DealStage
{
    /// <summary>The Market Post doesn't have its part of the round on the counter yet.</summary>
    SetsOut = 1,

    /// <summary>The Carts bring the other part.</summary>
    Brings = 2,

    /// <summary>Everything changed hands, and the Carts fetch what is left.</summary>
    Fetches = 3,

    /// <summary>It is off, and the Carts fetch what they brought.</summary>
    IsOff = 4,
}

/// <summary>A deal as either of its two Sides sees it.</summary>
/// <param name="IsDriver">True when the Carts are the viewer's.</param>
/// <param name="Place">Where they go, which both have to know.</param>
/// <param name="Brings">What the Carts bring each round, and take home for it.</param>
/// <param name="Brought">How much of this round is there, or was lost and counts as if it were.</param>
/// <param name="Waiting">How much lies there for the Carts.</param>
/// <param name="Owed">How much the one with the Market Post has to put out again.</param>
/// <param name="SecondsLeft">How long it still waits for the next thing to happen.</param>
/// <param name="End">Why it is off; null while it runs.</param>
public sealed record DealView(
    EntityId Id, SideId Other, bool IsDriver, EntityId Place, Vector3 PlaceAt, GoodAmount Brings, GoodAmount? Fetches, int Times, int Rounds, OfferRisk Risk,
    DealStage Stage, int Brought, int Waiting, int Owed, float SecondsLeft, DealEnd? End)
{
    /// <summary>How much is on Carts now, towards the Market Post or home from it.</summary>
    public int OnCarts { get; init; }

    /// <summary>True while Goods of the guest lie there, which keeps the Market Post standing.</summary>
    public bool HoldsGoods { get; init; }

    /// <summary>True while the viewer can call it off.</summary>
    public bool CanCallOff { get; init; }

    /// <summary>Who promised its Goods before the next Storm breaks; null when nobody did.</summary>
    public SideId? PromisedBy { get; init; }

    /// <summary>With such a promise, how much of the pay follows once the Goods are there, while the first part is still to change hands. Until then the deal is about that part alone.</summary>
    public int Rest { get; init; }

    /// <summary>Whose port it is at, when that is neither of the two: both bring their part there, and the viewer reads of its own Carts.</summary>
    public SideId? Port { get; init; }
}

/// <summary>Places in a Shelter one Side keeps for another.</summary>
/// <param name="Used">How many of the guests are in, or on their way there.</param>
/// <param name="Rooms">The buildings they are in.</param>
public sealed record LodgingView(EntityId Id, SideId Other, bool IsHost, int Places, int Used, ValueList<EntityId> Rooms)
{
    /// <summary>Who is inside, for the guest: it doesn't see into the building, and may call its people out. Empty for the Host, who sees them there.</summary>
    public ValueList<LodgerView> Lodgers { get; init; } = [];

    /// <summary>True while the viewer can call it off, with the Goods for it if there are any.</summary>
    public bool CanCallOff { get; init; }
}

/// <summary>One of the viewer's people inside another Side's <paramref name="Building"/>.</summary>
public sealed record LodgerView(EntityId Building, InsideUnitView Unit);

/// <summary>Another Side, as somebody to trade with.</summary>
/// <param name="HasMarketPost">Everyone hears of a Market Post that is open.</param>
/// <param name="IsMuted">True when the viewer takes no offers from it. It isn't told whether the other does.</param>
/// <param name="Kept">How many deals the two kept.</param>
/// <param name="Broken">How many of them the other broke.</param>
/// <param name="HasRobbed">True when it robbed a deal of the viewer's lately.</param>
public sealed record PartnerView(SideId Side, bool HasMarketPost, bool IsMuted, int Kept, int Broken, bool HasRobbed)
{
    /// <summary>True when it pays the viewer nothing in advance, as that broke more deals with it than it kept.</summary>
    public bool Distrusts { get; init; }

    /// <summary>True when its fighters were the first of the two to cross a border of the other.</summary>
    public bool HasCrossed { get; init; }

    /// <summary>True when those of the viewer were.</summary>
    public bool WasCrossed { get; init; }

    /// <summary>Whose port the two would trade Goods for Goods at, as neither has a Market Post that a road leads to; null when they don't need one, or there is none.</summary>
    public SideId? Port { get; init; }

    /// <summary>Whose port the two can meet at if an offer says so (<see cref="OfferTerms.Port"/>): the one nearest to both; null for none.</summary>
    public SideId? CommonPort { get; init; }
}
