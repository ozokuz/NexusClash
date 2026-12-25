using System.Linq;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Schemes as a viewer knows them.</summary>
public static partial class Observer
{
    private static BackMarketView? BackMarketOf(Match match) => match.BackMarket is BackMarket market
        ? new BackMarketView([.. market.Slots.Select(slot => new StallSlotView(slot.Offer, slot.Scheme, slot.Scheme == null ? SecondsUntil(match, slot.FillsAt) : 0f))])
        : null;

    private static PocketView? PocketViewOf(Match match, SideId side) =>
        match.BackMarket is BackMarket market && !match.IsBranch(side) ? new PocketView([.. market.PocketOf(side)], match.SchemePricePerMilleOf(side)) : null;

    private static float SecondsUntil(Match match, long tick) => SimMath.Max(0L, tick - match.Tick) / (float)TickRate.TicksPerSecond;
}
