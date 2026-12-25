using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Views;

/// <summary>What one Side is worth, as of the last update.</summary>
/// <param name="Worth">Its Worth, for everybody.</param>
/// <param name="Debt">Its Debt, for everybody; zero without one.</param>
/// <param name="Parts">What the Worth is made of, which gives away its Credits and its Goods: null but for the Side itself and Spectators.</param>
public sealed record SideWorthView(Credits Worth, Credits Debt, WorthBreakdown? Parts);
