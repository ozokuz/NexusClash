using System;
using System.Collections.Generic;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Victory;

namespace NexusClash.Match;

/// <summary>
/// Defeated Sides, read from the match's <see cref="MatchOutcome"/>: its victory rule Defeats a
/// Side that loses its last finished HQ or surrenders, destroys everything the Side has, and ends
/// the match when one Team (or, in a Draw, none) is left. The controller only plays what it decided:
/// <see cref="PlayVictoryEvents"/> raises <see cref="SideDefeated"/>, tells LAN Guests and ends the match here.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>Raised once for every Side as it is Defeated, after its Robots and buildings are destroyed.</summary>
    public event Action<SideId>? SideDefeated;

    /// <summary>The match's outcome: the Defeated Sides and, once it is over, who won. The same for every viewer.</summary>
    public MatchOutcome Outcome => _simulation?.Outcome ?? MatchOutcome.Ongoing;

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side) => Outcome.IsDefeated(side);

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
            MatchOutcome outcome = Outcome;
            List<IReadOnlyList<SideId>> placings = new();
            List<SideId> standing = new();
            foreach (SideId side in Sides)
            {
                if (!outcome.IsDefeated(side))
                {
                    standing.Add(side);
                }
            }

            if (standing.Count > 0)
            {
                placings.Add(standing);
            }

            for (int i = outcome.DefeatGroups.Count - 1; i >= 0; i--)
            {
                placings.Add(outcome.DefeatGroups[i]);
            }

            return placings;
        }
    }

    /// <summary>The Team that won, or null before the end, in a Draw or for an Interrupted match.</summary>
    public TeamId? WinningTeam => _interrupted ? null : Outcome.WinningTeam;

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
            foreach (SideId side in Sides)
            {
                if (TeamOf(side) != team)
                {
                    continue;
                }

                first ??= side;
                if (!IsDefeated(side))
                {
                    return side;
                }
            }

            return first;
        }
    }

    /// <summary>The Sides of the winning Team in Seat order, Defeated allies included; empty without a winner.</summary>
    public IReadOnlyList<SideId> WinningSides => WinningSide is SideId winner ? AlliesOf(winner) : Array.Empty<SideId>();

    /// <summary>True when a Side of the local player's Team still plays, so a Defeated player sees only their Team's fog.</summary>
    public bool HasStandingAlly(SideId side)
    {
        foreach (SideId ally in AlliesOf(side))
        {
            if (ally != side && !IsDefeated(ally))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Plays the match's Defeat events: the Spectator view follows, <see cref="SideDefeated"/> is
    /// raised per Side, and the LAN Host tells its Guests about each group Defeated together.
    /// </summary>
    private void PlayDefeats(List<NexusClash.Simulation.Matches.SideDefeated> defeats)
    {
        if (defeats.Count == 0)
        {
            return;
        }

        _fogOfWar?.FollowSpectating();
        foreach (NexusClash.Simulation.Matches.SideDefeated defeat in defeats)
        {
            SideDefeated?.Invoke(defeat.Side);
        }

        if (ActiveLanSession == null || !ActiveLanSession.IsLanHost || _lanSync == null)
        {
            return;
        }

        List<SideId> group = new();
        for (int i = 0; i < defeats.Count; i++)
        {
            group.Add(defeats[i].Side);
            if (i + 1 == defeats.Count || defeats[i + 1].Placing != defeats[i].Placing)
            {
                _lanSync.SendSidesDefeatedToGuests(group, defeats[i].Reason);
                group = new();
            }
        }
    }

    /// <summary>
    /// An HQ died or left: any HQ Deconstruct that loses its partner HQ is cancelled, and outside a
    /// tick the victory rule looks at once (inside a tick the Side phase ends with it).
    /// </summary>
    private void HandleHqDied(SideEntity entity)
    {
        if (entity is Building lostHq)
        {
            CancelHqDeconstructsWithoutAnotherHq(lostHq.Side);
        }

        if (HasMatchEnded || _runningTick || _simulation == null || (ActiveLanSession != null && ActiveLanSession.IsLanGuest))
        {
            return;
        }

        _simulation!.EvaluateVictory();
        PlayTickEvents();
    }

    /// <summary>
    /// Defeats <paramref name="sidesTogether"/> in one step for tests and staging, as the victory rule
    /// would: everything they have is destroyed and the match ends if one Team is left.
    /// </summary>
    internal void DefeatSides(IReadOnlyList<SideId> sidesTogether, MatchEndReason reason)
    {
        _simulation?.DefeatTogether(sidesTogether, reason);
        PlayTickEvents();
    }
}
