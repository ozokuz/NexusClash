using NexusClash.Match;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Auctions;

namespace NexusClash.Player;

/// <summary>Bidding with a key, which leaves everything else as it is.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>Bids what the lot under the hammer asks for next; false while there is none or the player's Team leads.</summary>
    private bool Bid(MatchController match) => AuctionBar.BidIn(match) is MatchOrder bid && HudOrders.Give(this, match, bid);
}
