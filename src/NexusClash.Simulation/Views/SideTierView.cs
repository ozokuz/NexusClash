using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// How far a Side has grown in a Match mode with Tiers. Everybody knows the Tier it was last heard to reach, and sees where an HQ is closed for the next one; only the Side
/// itself, whoever gives its Orders and a Spectator know the rest. What each Tier costs, wants and opens is in its <see cref="BuildRights"/>, and what was brought in the store of
/// role <see cref="Goods.StoreRole.Bill"/> at the HQ.
/// </summary>
/// <param name="Tier">The number of its Tier, 0 for the first; for others the last they heard of.</param>
public sealed record SideTierView(int Tier)
{
    /// <summary>For how many more seconds its HQ is closed; 0 while it is open.</summary>
    public float ClosedSeconds { get; init; }

    /// <summary>Where the closed HQ stands; null while it is open.</summary>
    public Vector3? ClosedAt { get; init; }

    /// <summary>What it was taught before its Tier opens it (<see cref="SideProgress.Learned"/>); empty when hidden.</summary>
    public ValueList<DefinitionId> Learned { get; init; } = [];

    /// <summary>What only the Side knows; null when hidden.</summary>
    public TierUpgradeView? Upgrade { get; init; }

    /// <summary>How far its colony has grown, told in the same way; null without one.</summary>
    public SideTierView? Colony { get; init; }

    /// <summary>For a colony, the technology that is open there and nowhere else; null for none, and when hidden.</summary>
    public DefinitionId? OpenHere { get; init; }
}

/// <summary>A Side's way to its next Tier, as it knows it itself.</summary>
/// <param name="Hq">The main HQ, which has the Tier; none without a finished one.</param>
/// <param name="IsRunning">True while the Bill is on the HQ, and until the next Tier is there.</param>
/// <param name="Choices">Which choice each line of the next Bill is paid with; empty at the last Tier.</param>
/// <param name="Needs">The needs of the next Tier in their order, and how far the Side is with each.</param>
public sealed record TierUpgradeView(EntityId Hq, bool IsRunning, ValueList<int> Choices, ValueList<TierNeedView> Needs);

/// <summary>One thing the next Tier needs besides its Bill, and how far the Side is with it.</summary>
/// <param name="Kind">What is needed.</param>
/// <param name="Amount">How much of it, as the kind counts.</param>
/// <param name="Provided">How much the Side has; null while no rule of the match looks at it, and then it counts as met.</param>
/// <param name="IsMet">True when the Side has enough.</param>
public sealed record TierNeedView(TierNeedKind Kind, int Amount, int? Provided, bool IsMet);
