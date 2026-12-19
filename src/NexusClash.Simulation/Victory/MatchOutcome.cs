using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// How the match stands under its victory rule, the same for every viewer: the Defeated Sides and,
/// once it is over, the winning Team or a Draw with the end reason and the tick it ended on.
/// </summary>
/// <param name="IsOver">True once the match has ended.</param>
/// <param name="WinningTeam">The Team that won; null before the end and in a Draw.</param>
/// <param name="IsDraw">True when the last Teams standing were all Defeated together.</param>
/// <param name="EndReason">Why the match ended; <see cref="MatchEndReason.None"/> before the end.</param>
/// <param name="DefeatGroups">
/// The Defeated Sides, one group per step that Defeated them, first to fall first. Sides in one group
/// share a placing and are in Seat order.
/// </param>
/// <param name="FinalTick">The tick the match ended on; 0 before the end.</param>
public sealed record MatchOutcome(
    bool IsOver,
    TeamId? WinningTeam,
    bool IsDraw,
    MatchEndReason EndReason,
    ValueList<ValueList<SideId>> DefeatGroups,
    long FinalTick)
{
    /// <summary>A match no Side has fallen in yet.</summary>
    public static MatchOutcome Ongoing { get; } = new(false, null, false, MatchEndReason.None, [], 0);

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side)
    {
        foreach (ValueList<SideId> group in DefeatGroups)
        {
            foreach (SideId defeated in group)
            {
                if (defeated == side)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
