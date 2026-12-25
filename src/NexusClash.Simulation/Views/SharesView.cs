using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Views;

/// <summary>The Shares of one Side, which everybody knows.</summary>
/// <param name="Holders">The holder of each Share, null for an open one: always <see cref="SideShares.Total"/>.</param>
/// <param name="Prices">What one costs and brings now.</param>
/// <param name="WaitTicks">How long the viewer's Side has to wait before it can buy one; 0 for a Spectator.</param>
public sealed record SideSharesView(ValueList<SideId?> Holders, SharePrices Prices, int WaitTicks);
