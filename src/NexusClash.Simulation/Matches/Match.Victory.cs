using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Defeat and the match's end, decided by the <see cref="IVictoryRule"/> chosen at creation (HQ
/// destruction by default). The rule is evaluated at the end of every Side phase, so Sides that lose
/// their last HQ in the same tick share a placing; a Surrender, or an HQ lost outside a tick, is
/// evaluated at once. A Defeated Side's Robots and buildings are destroyed then; its buildings (and
/// any other destroyed so far) leave the navmesh at once, its Robots at the tick's removal point. The <see cref="Outcome"/> is part of every keyframe and of the state hash.
/// </summary>
public sealed partial class Match
{
    private readonly List<SideId> _hqLosses = new();
    private readonly List<SideId> _surrenders = new();
    private MatchOutcome _outcome = MatchOutcome.Ongoing;
    private IVictoryRule? _victoryRule;

    /// <summary>How the match stands: the Defeated Sides and, once it is over, who won.</summary>
    public MatchOutcome Outcome => _outcome;

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    public IVictoryRule VictoryRule => _victoryRule ??= Settings.VictoryRule ?? new HqDestructionVictory();

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side) => _outcome.IsDefeated(side);

    /// <summary>Surrenders for <paramref name="side"/>; the victory rule takes it at once.</summary>
    public void Surrender(SideId side)
    {
        if (_outcome.IsOver || IsDefeated(side))
        {
            return;
        }

        _surrenders.Add(side);
        EvaluateVictory();
    }

    /// <summary>
    /// Asks the victory rule about the HQ losses and Surrenders since the last evaluation. The Side
    /// phase ends with it; the game calls it after an HQ is lost outside a tick.
    /// </summary>
    public void EvaluateVictory()
    {
        if (_hqLosses.Count == 0 && _surrenders.Count == 0)
        {
            return;
        }

        List<SideId> hqLosses = new(_hqLosses);
        List<SideId> surrenders = new(_surrenders);
        _hqLosses.Clear();
        _surrenders.Clear();
        int groupsBefore = _outcome.DefeatGroups.Count;
        VictoryRule.Evaluate(this, new VictoryContext(hqLosses, surrenders, DefeatAndDestroy, EndMatch));
        // Destroying a Defeated Side's HQs notes them as lost again; that is settled already.
        _hqLosses.Clear();
        if (_outcome.DefeatGroups.Count != groupsBefore)
        {
            // The Defeated Sides' footprints leave the navmesh now, before the Bot step paths.
            ApplyBuildingRemovals();
        }
    }

    /// <summary>
    /// Records Sides the LAN Host reports Defeated together, without destroying anything (the Host's
    /// snapshot removes it). Only for a LAN Guest, until it runs the simulation itself (#24).
    /// </summary>
    public void ApplyReplicatedDefeat(IReadOnlyList<SideId> sides, MatchEndReason reason) => RecordDefeat(sides, reason, destroy: false);

    /// <summary>Ends the match as the LAN Host reports it; a null winner is a Draw. Only for a LAN Guest (#24).</summary>
    public void ApplyReplicatedEnd(TeamId? winner, MatchEndReason reason) => EndMatch(winner, reason);

    /// <summary>Notes that <paramref name="building"/>, a finished HQ, left: the next evaluation looks at its Side.</summary>
    private void NoteHqLost(BuildingState building)
    {
        if (!building.IsUnderConstruction && IsHq(building) && !_hqLosses.Contains(building.Side))
        {
            _hqLosses.Add(building.Side);
        }
    }

    /// <summary>
    /// Defeats <paramref name="sides"/> together outside the victory rule, and ends the match when at
    /// most one Team is left. Only for staging and tests.
    /// </summary>
    public void DefeatTogether(IReadOnlyList<SideId> sides, MatchEndReason reason)
    {
        DefeatAndDestroy(sides, reason);
        ApplyBuildingRemovals();
        if (HqDestructionVictory.TryFindLastTeamStanding(this, out TeamId? winner))
        {
            EndMatch(winner, reason);
        }

        _hqLosses.Clear();
    }

    private void DefeatAndDestroy(IReadOnlyList<SideId> sides, MatchEndReason reason) => RecordDefeat(sides, reason, destroy: true);

    private void RecordDefeat(IReadOnlyList<SideId> sides, MatchEndReason reason, bool destroy)
    {
        if (_outcome.IsOver)
        {
            return;
        }

        List<SideId> group = new();
        int standingAfter = 0;
        foreach (SideId side in MatchFormats.Sides(Settings.Format))
        {
            if (IsDefeated(side))
            {
                continue;
            }

            if (Contains(sides, side))
            {
                group.Add(side);
            }
            else
            {
                standingAfter++;
            }
        }

        if (group.Count == 0)
        {
            return;
        }

        List<ValueList<SideId>> groups = new(_outcome.DefeatGroups);
        groups.Add([.. group]);
        _outcome = _outcome with { DefeatGroups = [.. groups] };
        if (destroy)
        {
            foreach (SideId side in group)
            {
                DestroyEverythingOf(side);
            }
        }

        foreach (SideId side in group)
        {
            _tickEvents.Add(new SideDefeated(_tick, side, Vector3.Zero, standingAfter + 1, reason));
        }
    }

    private void EndMatch(TeamId? winner, MatchEndReason reason)
    {
        if (_outcome.IsOver)
        {
            return;
        }

        _outcome = _outcome with { IsOver = true, WinningTeam = winner, IsDraw = winner == null, EndReason = reason, FinalTick = _tick };
        // Every Robot stops where it stands once the match is over.
        foreach (RobotState robot in _robots)
        {
            if (robot.IsAlive)
            {
                robot.Mover.Stop(this);
            }
        }

        SideId named = SideId.Cyan;
        if (winner is TeamId team)
        {
            foreach (SideId side in MatchFormats.Sides(Settings.Format))
            {
                if (MatchFormats.TeamOf(Settings.Format, side) == team)
                {
                    named = side;
                    break;
                }
            }
        }
        else if (_outcome.DefeatGroups.Count > 0)
        {
            named = _outcome.DefeatGroups[^1][0];
        }

        _tickEvents.Add(new MatchEnded(_tick, named, Vector3.Zero, _outcome));
    }

    /// <summary>Destroys every live Robot and building of <paramref name="side"/>, in entity-id order, each hit recorded.</summary>
    private void DestroyEverythingOf(SideId side)
    {
        foreach (RobotState robot in new List<RobotState>(_robots))
        {
            if (robot.Side == side && robot.IsAlive)
            {
                DealDamage(robot.Id, robot.Hp, EntityId.None);
            }
        }

        foreach (BuildingState building in new List<BuildingState>(_buildings))
        {
            if (building.Side == side && building.IsAlive)
            {
                DealDamage(building.Id, building.Hp, EntityId.None);
            }
        }
    }

    /// <summary>Walks the outcome: over, winner, Draw, end reason, final tick, then the defeat groups.</summary>
    private void WalkOutcome(IStateWalker walker)
    {
        bool isOver = _outcome.IsOver;
        int winner = _outcome.WinningTeam is TeamId team ? team.Index : -1;
        bool isDraw = _outcome.IsDraw;
        int reason = (int)_outcome.EndReason;
        long finalTick = _outcome.FinalTick;
        walker.Walk(ref isOver);
        walker.Walk(ref winner);
        walker.Walk(ref isDraw);
        walker.Walk(ref reason);
        walker.Walk(ref finalTick);
        int groupCount = _outcome.DefeatGroups.Count;
        walker.Walk(ref groupCount);
        List<ValueList<SideId>> groups = new();
        for (int g = 0; g < groupCount; g++)
        {
            ValueList<SideId>? group = walker.IsReading ? null : _outcome.DefeatGroups[g];
            int count = group?.Count ?? 0;
            walker.Walk(ref count);
            List<SideId> sides = new();
            for (int i = 0; i < count; i++)
            {
                int side = group == null ? 0 : (int)group[i];
                walker.Walk(ref side);
                sides.Add((SideId)side);
            }

            groups.Add([.. sides]);
        }

        if (walker.IsReading)
        {
            _outcome = new MatchOutcome(isOver, winner < 0 ? null : new TeamId(winner), isDraw, (MatchEndReason)reason, [.. groups], finalTick);
            _hqLosses.Clear();
            _surrenders.Clear();
        }
    }

    private static bool Contains(IReadOnlyList<SideId> sides, SideId side)
    {
        foreach (SideId candidate in sides)
        {
            if (candidate == side)
            {
                return true;
            }
        }

        return false;
    }
}
