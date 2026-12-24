using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// A Deposit the viewer sees now or its Team has found. Out of sight, <see cref="Yield"/> is the
/// Yield the Team last saw, frozen until it looks again.
/// </summary>
/// <param name="IsVisible">True when the viewer sees it now.</param>
public sealed record DepositView(EntityId Id, DefinitionId Good, Vector3 Position, int MaxYield, int Yield, bool IsVisible)
{
    public bool IsDepleted => Yield <= 0;
}
