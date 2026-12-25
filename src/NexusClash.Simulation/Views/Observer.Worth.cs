using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Worth as a viewer knows it.</summary>
public static partial class Observer
{
    private static SideWorthView? WorthViewOf(Match match, SideId side, bool isOpen) =>
        match.WorthOf(side) is WorthBreakdown worth ? new SideWorthView(worth.Worth, worth.Debt, isOpen ? worth : null) : null;
}
