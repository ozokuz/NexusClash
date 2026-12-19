using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// The HQ destruction victory rule: a Side is Defeated when it surrenders or loses its last finished
/// HQ (another finished HQ keeps it in). Sides that fall in the same evaluation share a placing. A
/// Team loses once all its Sides are Defeated; the last Team standing wins, and if the last Teams
/// fall together the match is a Draw.
/// </summary>
public sealed class HqDestructionVictory : IVictoryRule
{
    public void Evaluate(Match match, VictoryContext context)
    {
        if (match.Outcome.IsOver)
        {
            return;
        }

        List<SideId> fallen = new();
        MatchEndReason reason = MatchEndReason.HqDestroyed;
        foreach (SideId side in context.Surrenders)
        {
            if (!match.Outcome.IsDefeated(side) && !fallen.Contains(side))
            {
                fallen.Add(side);
                reason = MatchEndReason.Surrendered;
            }
        }

        foreach (SideId side in context.SidesThatLostAnHq)
        {
            if (!match.Outcome.IsDefeated(side) && !fallen.Contains(side) && match.CountFinishedHqs(side) == 0)
            {
                fallen.Add(side);
            }
        }

        if (fallen.Count == 0)
        {
            return;
        }

        context.Defeat(fallen, reason);
        if (TryFindLastTeamStanding(match, out TeamId? standing))
        {
            context.End(standing, reason);
        }
    }

    /// <summary>
    /// True when at most one Team has a Side still standing; <paramref name="team"/> is that Team, or
    /// null when none is left (a Draw).
    /// </summary>
    public static bool TryFindLastTeamStanding(Match match, out TeamId? team)
    {
        team = null;
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            if (match.Outcome.IsDefeated(side))
            {
                continue;
            }

            TeamId sideTeam = MatchFormats.TeamOf(match.Settings.Format, side);
            if (team != null && team != sideTeam)
            {
                team = null;
                return false;
            }

            team = sideTeam;
        }

        return true;
    }
}
