using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Shares as a viewer knows them: all of it, and its own wait.</summary>
public static partial class Observer
{
    /// <summary>The Side the Seat of <paramref name="seat"/> buys Shares for: the one it gives Orders for that isn't a Branch, after a buyout its partner's. Null for a Spectator.</summary>
    private static SideId? TraderOf(Match match, SideId? seat)
    {
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            if (seat is SideId player && match.Control.MayOrder(player, side) && !match.IsBranch(side))
            {
                return side;
            }
        }

        return seat;
    }

    private static SideSharesView? SharesViewOf(Match match, SideId side, SideId? viewer, System.Predicate<SideId> mayKnow) =>
        match.SharesOf(side) is SideShares shares && !match.IsBranch(side)
            ? new SideSharesView([.. shares.HoldersAs(mayKnow)], match.SharePricesOf(side, viewer)!.Value, viewer is SideId buyer ? match.ShareWaitOf(buyer, side) : 0)
            {
                PricePerMille = match.SharePricePerMilleOf(side),
            }
            : null;
}
