using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Auctions and Patents as a viewer knows them.</summary>
public static partial class Observer
{
    /// <summary>The Auction House for <paramref name="seat"/>, null for a Spectator. Offers of licences are the only thing in it that isn't for everybody, and leave the Host only here.</summary>
    private static AuctionHouseView? AuctionHouseOf(Match match, SideId? seat)
    {
        if (match.AuctionHouse is not AuctionHouse house)
        {
            return null;
        }

        bool Mine(SideId side) => seat is not SideId player || match.Control.MayOrder(player, side);
        return new AuctionHouseView(
            house.Current is Auction auction
                ? new AuctionView(auction.Id, auction.Kind, auction.Patent, SecondsUntil(match, auction.EndsAt), auction.Leader, auction.Bid, match.NextBid)
                : null,
            [.. house.Upcoming.Select(lot => new UpcomingLotView(lot.Kind, lot.Patent, SecondsUntil(match, lot.OpensAt)))],
            [
                .. house.Patents.Select(held => new PatentView(
                    held.Patent, held.Owner, held.Licence?.Side, held.Licence?.Each ?? default, held.Licence?.IsEnding == true,
                    held.Offer is LicenceOffer offer && (Mine(held.Owner) || Mine(offer.To)) ? offer : null)),
            ]);
    }
}
