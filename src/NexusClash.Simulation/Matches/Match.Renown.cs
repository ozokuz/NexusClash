using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who is about to win by Renown (<see cref="RenownVictoryRecord"/>). A Side that has enough of it, and more than every rival, is on its last stretch: it wins when that is still so at the end of whole Weather cycles, and
/// begins again from nothing when it isn't for a moment. Everybody hears of both.
/// </summary>
public sealed partial class Match
{
    /// <summary>The first whole Weather cycle of the last stretch of each Side; 0 for one that isn't on it.</summary>
    private int[]? _renownSince;

    /// <summary>Null in a match that isn't won by Renown.</summary>
    internal RenownVictoryRecord? RenownRule => PeopleRules?.Victory;

    private int[] RenownSince => _renownSince ??= new int[_sides.Count];

    /// <summary>At the end of how many Weather cycles <paramref name="side"/> wins, the one that is on counted; 0 when it isn't on its last stretch.</summary>
    internal int RenownWinsIn(SideId side) => RenownRule is RenownVictoryRecord rule && RenownSince[(int)side] is > 0 and int since ? since + rule.Cycles - WeatherCycle : 0;

    /// <summary>Looks who is on the last stretch. What a Side reaches as a cycle begins counts from its first moment on, and what it reaches later from the next.</summary>
    /// <param name="isNewCycle">True as a Weather cycle begins.</param>
    private void WatchRenown(bool isNewCycle = false)
    {
        if (RenownRule is not RenownVictoryRecord rule || _outcome.IsOver)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            ref int since = ref RenownSince[(int)side];
            bool isAhead = IsAheadByRenown(rule, side);
            bool isNews = isAhead != (since > 0);
            if (isNews)
            {
                since = !isAhead ? 0 : isNewCycle ? WeatherCycle : WeatherCycle + 1;
            }

            // Everybody is reminded as its next cycle begins.
            if (isNews || (isNewCycle && since > 0 && RenownWinsIn(side) > 0))
            {
                _tickEvents.Add(new RenownStretch(_tick, side, HqPlaceOf(side), RenownWinsIn(side)));
            }
        }
    }

    private bool IsAheadByRenown(RenownVictoryRecord rule, SideId side)
    {
        if (RenownOf(side) < rule.Renown || IsOutOfPlay(side))
        {
            return false;
        }

        foreach (SideId other in _sides)
        {
            if (!AreAllies(side, other) && !IsOutOfPlay(other) && RenownOf(other) >= RenownOf(side))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The Sides whose last stretch is over.</summary>
    private IReadOnlyList<SideId> FindRenowned()
    {
        List<SideId>? renowned = null;
        foreach (SideId side in RenownRule == null ? [] : _sides)
        {
            if (RenownSince[(int)side] > 0 && RenownWinsIn(side) <= 0)
            {
                (renowned ??= []).Add(side);
            }
        }

        return renowned ?? (IReadOnlyList<SideId>)[];
    }

    private void WalkRenown(IStateWalker walker)
    {
        for (int i = 0; RenownRule != null && i < RenownSince.Length; i++)
        {
            walker.Walk(ref RenownSince[i]);
        }
    }
}
