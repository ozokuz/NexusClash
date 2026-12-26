using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Views;

/// <summary>The Shares of one Side, which everybody knows.</summary>
/// <param name="Holders">The holder of each Share, null for an open one and <see cref="SideId.Neutral"/> for one that a gentleman holds for somebody the viewer may not know: always <see cref="SideShares.Total"/>.</param>
/// <param name="Prices">What one costs and brings now.</param>
/// <param name="WaitTicks">How long the viewer's Side has to wait before it can buy one; 0 for a Spectator.</param>
public sealed record SideSharesView(ValueList<SideId?> Holders, SharePrices Prices, int WaitTicks)
{
    /// <summary>What they cost now, in thousandths of what the Worth makes them; 1000 unless a card moved it.</summary>
    public int PricePerMille { get; init; } = 1000;
}
