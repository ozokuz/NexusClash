using System;
using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Victory;

namespace NexusClash.Match;

/// <summary>
/// Who stands, who fell and who won, read from the match's <see cref="MatchOutcome"/> in its
/// <see cref="MatchFormat"/>: the same for every viewer. An Interrupted match has no winner.
/// </summary>
internal readonly record struct MatchPlacings(MatchOutcome Outcome, MatchFormat Format, bool Interrupted)
{
    /// <summary>The Defeated Sides in the order they fell; Sides that fell together are in Seat order.</summary>
    public IReadOnlyList<SideId> DefeatedSides
    {
        get
        {
            List<SideId> order = new();
            foreach (ValueList<SideId> group in Outcome.DefeatGroups)
            {
                order.AddRange(group);
            }

            return order;
        }
    }

    /// <summary>
    /// The Sides by placing, first place first: the Sides still standing, then the Defeated Sides
    /// from the last to fall to the first. Sides Defeated together share a placing.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<SideId>> Placings
    {
        get
        {
            List<IReadOnlyList<SideId>> placings = new();
            List<SideId> standing = new();
            foreach (SideId side in MatchFormats.Sides(Format))
            {
                if (!Outcome.IsDefeated(side))
                {
                    standing.Add(side);
                }
            }

            if (standing.Count > 0)
            {
                placings.Add(standing);
            }

            for (int i = Outcome.DefeatGroups.Count - 1; i >= 0; i--)
            {
                placings.Add(Outcome.DefeatGroups[i]);
            }

            return placings;
        }
    }

    /// <summary>The Team that won, or null before the end, in a Draw or for an Interrupted match.</summary>
    public TeamId? WinningTeam => Interrupted ? null : Outcome.WinningTeam;

    /// <summary>
    /// The winning Team's first Side still standing (its first Side if none is), or null before the
    /// end, in a Draw or for an Interrupted match.
    /// </summary>
    public SideId? WinningSide
    {
        get
        {
            if (WinningTeam is not TeamId team)
            {
                return null;
            }

            SideId? first = null;
            foreach (SideId side in MatchFormats.Sides(Format))
            {
                if (MatchFormats.TeamOf(Format, side) != team)
                {
                    continue;
                }

                first ??= side;
                if (!Outcome.IsDefeated(side))
                {
                    return side;
                }
            }

            return first;
        }
    }

    /// <summary>The Sides of the winning Team in Seat order, Defeated allies included; empty without a winner.</summary>
    public IReadOnlyList<SideId> WinningSides =>
        WinningSide is SideId winner ? MatchFormats.AlliesOf(Format, winner) : Array.Empty<SideId>();

    /// <summary>
    /// The Side whose defeat ended the match (the one that surrendered, when the match ended by
    /// Surrender), or null before the end.
    /// </summary>
    public SideId? LosingSide(bool hasEnded) => hasEnded && Outcome.DefeatGroups.Count > 0
        ? Outcome.DefeatGroups[^1][0]
        : WinningSide is SideId winner ? MatchFormats.EnemiesOf(Format, winner)[0] : null;

    /// <summary>True when a Side of <paramref name="side"/>'s Team other than it still plays.</summary>
    public bool HasStandingAlly(SideId side)
    {
        foreach (SideId ally in MatchFormats.AlliesOf(Format, side))
        {
            if (ally != side && !Outcome.IsDefeated(ally))
            {
                return true;
            }
        }

        return false;
    }
}
