using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// A Deposit the viewer sees now or its Team has found. Out of sight, <see cref="Yield"/> is the
/// Yield the Team last saw, frozen until it looks again.
/// </summary>
/// <param name="IsVisible">True when the viewer sees it now.</param>
/// <param name="Kind">What becomes of it as it is gathered. It never changes, so it gives nothing away about a Deposit out of sight.</param>
public sealed record DepositView(EntityId Id, DefinitionId Good, Vector3 Position, int MaxYield, int Yield, bool IsVisible, DepositKind Kind = DepositKind.Finite)
{
    /// <summary>True when it grew when the viewer last saw it: alive, and not yet full.</summary>
    public bool IsGrowing => Kind == DepositKind.Renewable && Yield > 0 && Yield < MaxYield;

    /// <summary>True for one last seen empty that grows back in time.</summary>
    public bool WillReturn => Kind == DepositKind.Renewable && IsDepleted;

    public bool IsDepleted => Yield <= 0;

    /// <summary>Whether it was planted and whether it still had to grow up when the viewer last saw it.</summary>
    public DepositYouth Youth { get; init; }

    /// <summary>True for one that isn't grown: it gives no cover yet.</summary>
    public bool IsYoung => Youth is DepositYouth.Regrown or DepositYouth.Planted;
}
