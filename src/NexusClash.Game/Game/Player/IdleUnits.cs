using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>Finds a Side's Idle Units, in the match's Unit order, for the Idle finder.</summary>
public static class IdleUnits
{
    /// <summary>Fills <paramref name="into"/> with the Side's Idle Units but its Hero, which has its own key; only those of <paramref name="type"/> when given.</summary>
    public static void Collect(MatchController match, SideId side, DefinitionId? type, List<Unit> into)
    {
        into.Clear();
        IReadOnlyList<Unit> units = match.GetUnits(side);
        for (int i = 0; i < units.Count; i++)
        {
            Unit unit = units[i];
            if ((type == null ? unit.Definition is { IsHero: false } : unit.Type == type) && unit.IsIdle(match))
            {
                into.Add(unit);
            }
        }
    }

    /// <summary>Counts the Side's Idle Units of <paramref name="type"/>.</summary>
    public static int Count(MatchController match, SideId side, DefinitionId type)
    {
        int count = 0;
        IReadOnlyList<Unit> units = match.GetUnits(side);
        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].Type == type && units[i].IsIdle(match))
            {
                count++;
            }
        }

        return count;
    }
}
