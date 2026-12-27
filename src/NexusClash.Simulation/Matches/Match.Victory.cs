using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Defeat and the match's end, decided by the <see cref="IVictoryRule"/> the Match mode names. The rule is evaluated at the end of every Side phase, so Sides that lose
/// their last HQ in the same tick share a placing; a Surrender, or an HQ lost outside a tick, is
/// evaluated at once. A Defeated Side's Units and buildings are destroyed then; its buildings (and
/// any other destroyed so far) leave the navmesh at once, its Units at the tick's removal point. The <see cref="Outcome"/> is part of every keyframe and of the state hash.
/// </summary>
public sealed partial class Match
{
    private readonly List<SideId> _hqLosses = new();
    private readonly List<SideId> _surrenders = new();
    private MatchOutcome _outcome = MatchOutcome.Ongoing;

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    private readonly IVictoryRule _victoryRule;

    /// <summary>Goes beside it, and does nothing in a match that isn't won by Renown.</summary>
    private readonly RenownVictory _renownVictory = new();

    /// <summary>How the match stands: the Defeated Sides and, once it is over, who won.</summary>
    public MatchOutcome Outcome => _outcome;

    /// <summary>True once <paramref name="side"/> is out of the match.</summary>
    public bool IsDefeated(SideId side) => _outcome.IsDefeated(side);

    /// <summary>Surrenders for <paramref name="side"/>, as its Surrender order does; the victory rule takes it at once.</summary>
    private void Surrender(SideId side)
    {
        if (_outcome.IsOver || IsDefeated(side))
        {
            return;
        }

        if (_finalCalls.FindIndex(call => call.Side == side) is >= 0 and int index)
        {
            // Nobody escapes a buyer by giving up: the Final Call is over at once.
            BuyOut(_finalCalls[index]);
            EvaluateVictory([side]);
            return;
        }

        DissolveShares(side);
        CheckFinalCalls();
        _surrenders.Add(side);
        EvaluateVictory();
    }

    /// <summary>
    /// Asks the victory rule about the HQ losses and Surrenders since the last evaluation. The Side
    /// phase ends with it; the game calls it after an HQ is lost outside a tick.
    /// </summary>
    /// <param name="boughtOut">The Sides bought out just now.</param>
    /// <param name="isClosingBell">True when the match has to end now.</param>
    private void EvaluateVictory(IReadOnlyList<SideId>? boughtOut = null, bool isClosingBell = false)
    {
        IReadOnlyList<SideId> renowned = FindRenowned();
        if (_hqLosses.Count == 0 && _surrenders.Count == 0 && boughtOut == null && !isClosingBell && renowned.Count == 0)
        {
            return;
        }

        List<SideId> hqLosses = new(_hqLosses);
        List<SideId> surrenders = new(_surrenders);
        _hqLosses.Clear();
        _surrenders.Clear();
        int groupsBefore = _outcome.DefeatGroups.Count;
        VictoryContext context = new(hqLosses, surrenders, boughtOut ?? [], isClosingBell, renowned, DefeatAndDestroy, PlaceOut, EndMatch);
        _victoryRule.Evaluate(this, context);
        _renownVictory.Evaluate(this, context);
        // Destroying a Defeated Side's HQs notes them as lost again; that is settled already.
        _hqLosses.Clear();
        if (_outcome.DefeatGroups.Count != groupsBefore)
        {
            // The Defeated Sides' footprints leave the navmesh now, before the Bot step paths.
            ApplyBuildingRemovals();
        }
    }

    /// <summary>Notes that <paramref name="building"/>, a finished HQ, left: the next evaluation looks at its Side.</summary>
    private void NoteHqLost(BuildingState building)
    {
        if (!building.IsUnderConstruction && IsHq(building) && !_hqLosses.Contains(building.Side))
        {
            _hqLosses.Add(building.Side);
        }
    }

    private void DefeatAndDestroy(IReadOnlyList<SideId> sides, MatchEndReason reason) => RecordDefeat(sides, reason, destroy: true);

    private void PlaceOut(IReadOnlyList<SideId> sides, MatchEndReason reason) => RecordDefeat(sides, reason, destroy: false);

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
            foreach (SideId side in group.SelectMany(GroupOf))
            {
                DestroyEverythingOf(side);
            }
        }

        foreach (SideId side in group)
        {
            DropStakesOf(side);
            _roads?.DropPlansOf(side);
            DropContractOf(side);
            CloseDeskOf(side);
            LeaveAuctionHouse(side);
            LeaveMapEvent(GroupOf(side));
            SettleGladesOf(GroupOf(side));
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
        // Every Unit stops where it stands once the match is over.
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive)
            {
                unit.Mover.Stop(this);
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

    /// <summary>Destroys every live Unit and building of <paramref name="side"/>, in entity-id order, each hit recorded.</summary>
    private void DestroyEverythingOf(SideId side)
    {
        foreach (UnitState unit in new List<UnitState>(_units))
        {
            if (unit.Side == side && unit.IsAlive)
            {
                DealDamage(unit.Id, unit.Hp, EntityId.None);
            }
        }

        foreach (UnitState wounded in Wounded)
        {
            if (wounded.Side == side)
            {
                wounded.TakeDamage(wounded.Hp);
            }
        }

        if (HeroAwayOf(side) is UnitState away)
        {
            away.TakeDamage(away.Hp);
        }

        foreach (BuildingState building in new List<BuildingState>(_buildings))
        {
            if (building.Side == side && building.IsAlive)
            {
                building.StopCrank();
                DealDamage(building.Id, building.Hp, EntityId.None);
            }
        }

        LoseCartsOf(side);
        RemoveTrapsOf(side);
    }

    /// <summary>Walks the outcome: over, winner, Draw, end reason, final tick, the defeat groups, then the HQ losses and Surrenders not yet evaluated.</summary>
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
        }

        WalkSides(walker, _hqLosses);
        WalkSides(walker, _surrenders);
    }

    private static void WalkSides(IStateWalker walker, List<SideId> sides)
    {
        int count = sides.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            sides.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            int side = walker.IsReading ? 0 : (int)sides[i];
            walker.Walk(ref side);
            if (walker.IsReading)
            {
                sides.Add((SideId)side);
            }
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
