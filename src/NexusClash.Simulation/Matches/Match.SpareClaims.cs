using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Claims that a Map event left on sale: whoever pays first has them.</summary>
public sealed partial class Match
{
    private int _spareClaims;
    private Credits _spareClaimPrice;

    /// <summary>How many Claims anybody can buy now, and for how much each.</summary>
    internal (int Count, Credits Price) SpareClaims => (_spareClaims, _spareClaimPrice);

    void IEventHost.GiveClaims(SideId side, int claims)
    {
        LandOf(side)?.AddClaims(claims);
        NoteGain(side, claims: claims);
    }

    void IEventHost.OfferClaims(int claims, Credits price)
    {
        _spareClaims += claims;
        _spareClaimPrice = price;
    }

    private OrderRejection BuyClaim(SideId side)
    {
        if (LandOf(side) is not SideLand land || _spareClaims == 0)
        {
            return OrderRejection.NoClaimForSale;
        }

        OrderRejection rejection = Pay(side, _spareClaimPrice);
        if (rejection == OrderRejection.None)
        {
            _spareClaims--;
            land.AddClaims(1);
        }

        return rejection;
    }
}
