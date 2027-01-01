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
    /// <summary>The ground it covers, X by Z in metres.</summary>
    public required Vector2 Footprint { get; init; }

    /// <summary>The fill of the Environment it is a piece of; null for any other Deposit. It never changes, as its <see cref="Footprint"/>.</summary>
    public DefinitionId? Fill { get; init; }

    /// <summary>Its Good for whatever looks for a Deposit of that Good as a place to build on or beside; null for a piece of a fill, which only stands in the way there.</summary>
    public DefinitionId? PlaceGood => Fill == null ? Good : null;

    /// <summary>True for a piece of a fill that nobody can clear away.</summary>
    public bool IsFixed { get; init; }

    /// <summary>True for a piece of a fill that somebody can clear away.</summary>
    public bool CanBeCleared => Fill != null && !IsFixed;

    /// <summary>False for a piece of a fill that Stations send nobody to, whatever Good it gives. It never changes.</summary>
    public bool IsForStations { get; init; } = true;

    /// <summary>True for a piece of a fill that gives nothing and still stood when the viewer last saw it.</summary>
    public bool StandsEmpty { get; init; }

    /// <summary>True when it grew when the viewer last saw it: alive, and not yet full.</summary>
    public bool IsGrowing => Kind == DepositKind.Renewable && Yield > 0 && Yield < MaxYield;

    /// <summary>True for one last seen empty that grows back in time.</summary>
    public bool WillReturn => Kind == DepositKind.Renewable && IsDepleted;

    /// <summary>True when nothing of it was left when the viewer last saw it: its place was open.</summary>
    public bool IsDepleted => Yield <= 0 && !StandsEmpty;

    /// <summary>True while the viewer sees it burn. Of one out of sight nobody is told.</summary>
    public bool IsBurning { get; init; }

    /// <summary>How much of the work of clearing it is done, in whole percent, for a piece of a fill that the viewer sees now. 0 for one nobody has worked on, and for one out of sight.</summary>
    public int ClearedPercent { get; init; }

    /// <summary>Whether it was planted and whether it still had to grow up when the viewer last saw it.</summary>
    public DepositYouth Youth { get; init; }

    /// <summary>True for one that isn't grown: it gives no cover yet.</summary>
    public bool IsYoung => Youth is DepositYouth.Regrown or DepositYouth.Planted;
}
