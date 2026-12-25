using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Buyouts as a viewer knows them: all of it. And what a viewer sees with once Sides change hands.</summary>
public static partial class Observer
{
    private static BuyoutsView? BuyoutsOf(Match match) => match.ClosingBellTick is long bell
        ? new BuyoutsView([.. match.FinalCalls], [.. match.Buyouts], bell, match.HeldSharePricePerMille)
        : null;

    /// <summary>
    /// The Side whose Team <paramref name="viewer"/> sees with; null for a spectator, who sees everything. That is its own Side, unless it was bought out and is on its buyer's Team now: then a
    /// partner that is still on the old one. A player who was bought and has no such partner watches as a spectator, with everybody's books open.
    /// </summary>
    private static SideId? SightOf(Match match, Viewer viewer)
    {
        if (viewer.Side is not SideId seat || !match.IsBranch(seat))
        {
            return viewer.Side;
        }

        foreach (SideId partner in MatchFormats.AlliesOf(match.Settings.Format, seat))
        {
            if (!match.IsBranch(partner))
            {
                return partner;
            }
        }

        return null;
    }
}
