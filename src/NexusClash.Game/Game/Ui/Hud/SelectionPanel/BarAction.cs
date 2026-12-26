using NexusClash.Simulation.Orders;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>A button of the <see cref="SettlementBar"/>: what it says, what its tooltip adds, and the Order it gives.</summary>
/// <param name="Body">What the Order does, for the tooltip.</param>
public sealed record BarAction(string Text, string Body, MatchOrder Order)
{
    /// <summary>True for what is chosen now.</summary>
    public bool IsOn { get; init; }

    /// <summary>Why it can't be given now; null when it can.</summary>
    public string? Warning { get; init; }
}
