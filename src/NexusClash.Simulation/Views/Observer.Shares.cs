using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Shares as a viewer knows them: all of it, and its own wait.</summary>
public static partial class Observer
{
    private static SideSharesView? SharesViewOf(Match match, SideId side, SideId? viewer) =>
        match.SharesOf(side) is SideShares shares && !match.IsBranch(side)
            ? new SideSharesView([.. shares.Holders], match.SharePricesOf(side, viewer)!.Value, viewer is SideId buyer ? match.ShareWaitOf(buyer, side) : 0)
            : null;
}
