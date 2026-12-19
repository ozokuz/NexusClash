using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;

namespace NexusClash.Match;

/// <summary>
/// Defeated Sides: a Side is Defeated when it has no finished HQ left or it surrenders, and everything it
/// still has is destroyed at once. A Team loses when all its Sides are Defeated; the last Team
/// standing wins. HQs destroyed during a simulation tick are resolved together at the end of that
/// tick, so Sides that fall in the same tick share a placing and, if no Team is left, the match is a
/// Draw.
/// </summary>
public sealed partial class MatchController
{
    private readonly List<List<SideId>> defeatGroups = new();
    private readonly HashSet<SideId> defeated = new();
    private readonly List<SideId> pendingHqDefeats = new();
    private bool runningTick;

    /// <summary>Raised once for every Side as it is Defeated, after its Robots and buildings are destroyed.</summary>
    public event Action<SideId>? SideDefeated;

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side) => defeated.Contains(side);

    /// <summary>The Defeated Sides in the order they fell; Sides that fell together are in Seat order.</summary>
    public IReadOnlyList<SideId> DefeatedSides
    {
        get
        {
            List<SideId> order = new();
            foreach (List<SideId> group in defeatGroups)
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
            foreach (SideId side in Sides)
            {
                if (!defeated.Contains(side))
                {
                    standing.Add(side);
                }
            }

            if (standing.Count > 0)
            {
                placings.Add(standing);
            }

            for (int i = defeatGroups.Count - 1; i >= 0; i--)
            {
                placings.Add(defeatGroups[i]);
            }

            return placings;
        }
    }

    /// <summary>The Team that won, or null before the end, in a Draw or for an Interrupted match.</summary>
    public TeamId? WinningTeam => winningSide is SideId winner ? TeamOf(winner) : null;

    /// <summary>The Sides of the winning Team in Seat order, Defeated allies included; empty without a winner.</summary>
    public IReadOnlyList<SideId> WinningSides => winningSide is SideId winner ? AlliesOf(winner) : Array.Empty<SideId>();

    /// <summary>True when a Side of the local player's Team still plays, so a Defeated player sees only their Team's fog.</summary>
    public bool HasStandingAlly(SideId side)
    {
        foreach (SideId ally in AlliesOf(side))
        {
            if (ally != side && !defeated.Contains(ally))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Defeats <paramref name="sidesTogether"/> in one step: they share a placing. Then checks for a winner.</summary>
    internal void DefeatSides(IReadOnlyList<SideId> sidesTogether, MatchEndReason reason)
    {
        List<SideId> group = new();
        foreach (SideId side in Sides)
        {
            if (!defeated.Contains(side) && Contains(sidesTogether, side))
            {
                group.Add(side);
            }
        }

        if (group.Count == 0)
        {
            return;
        }

        defeatGroups.Add(group);
        foreach (SideId side in group)
        {
            defeated.Add(side);
        }

        BeginNavigationRebakeBatch();
        try
        {
            foreach (SideId side in group)
            {
                DestroyEverythingOf(side);
            }
        }
        finally
        {
            EndNavigationRebakeBatch();
        }
        fogOfWar?.FollowSpectating();
        foreach (SideId side in group)
        {
            SideDefeated?.Invoke(side);
        }

        if (ActiveLanSession != null && ActiveLanSession.IsLanHost)
        {
            lanSync?.SendSidesDefeatedToGuests(group, reason);
        }

        ResolveLastTeamStanding(reason);
    }

    private void ResolveLastTeamStanding(MatchEndReason reason)
    {
        TeamId? standing = null;
        SideId firstStanding = default;
        foreach (SideId side in Sides)
        {
            if (defeated.Contains(side))
            {
                continue;
            }

            if (standing == null)
            {
                standing = TeamOf(side);
                firstStanding = side;
            }
            else if (standing != TeamOf(side))
            {
                return;
            }
        }

        if (standing == null)
        {
            RecordAuthoritativeMatchDraw(reason);
        }
        else
        {
            RecordAuthoritativeMatchWinner(firstStanding, reason);
        }
    }

    private void DestroyEverythingOf(SideId side)
    {
        if (!sides.TryGetValue(side, out SideState? state))
        {
            return;
        }

        List<SideEntity> doomed = new();
        foreach (Robot robot in state.Robots)
        {
            doomed.Add(robot);
        }

        foreach (Building building in state.Buildings)
        {
            doomed.Add(building);
        }

        foreach (SideEntity entity in doomed)
        {
            if (GodotObject.IsInstanceValid(entity) && entity.IsAlive)
            {
                entity.TakeDamage(entity.CurrentHp);
            }
        }
    }

    private void HandleHqDied(SideEntity entity)
    {
        if (entity is Building lostHq)
        {
            CancelHqDeconstructsWithoutAnotherHq(lostHq.Side);
        }

        if (HasMatchEnded || (ActiveLanSession != null && ActiveLanSession.IsLanGuest) || entity is not Building hq
            || defeated.Contains(hq.Side) || CountFinishedHqs(hq.Side) > 0)
        {
            return;
        }

        if (runningTick)
        {
            if (!pendingHqDefeats.Contains(hq.Side))
            {
                pendingHqDefeats.Add(hq.Side);
            }

            return;
        }

        DefeatSides([hq.Side], MatchEndReason.HqDestroyed);
    }

    /// <summary>Defeats together every Side whose HQ fell during the tick that just ran.</summary>
    private void ResolveHqDefeatsOfTick()
    {
        if (pendingHqDefeats.Count == 0)
        {
            return;
        }

        List<SideId> fallen = new(pendingHqDefeats);
        pendingHqDefeats.Clear();
        if (!HasMatchEnded)
        {
            DefeatSides(fallen, MatchEndReason.HqDestroyed);
        }
    }

    private void ResetDefeats()
    {
        defeatGroups.Clear();
        defeated.Clear();
        pendingHqDefeats.Clear();
    }

    private static bool Contains(IReadOnlyList<SideId> list, SideId side)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == side)
            {
                return true;
            }
        }

        return false;
    }
}
