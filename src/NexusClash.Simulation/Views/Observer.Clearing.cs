using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What the viewer's Team is about to clear.</summary>
public static partial class Observer
{
    /// <summary>Every Clear Order of a Unit on the Team of <paramref name="side"/>, each once however many Units have it. None for a Spectator, who is on no Team.</summary>
    private static ValueList<ClearOrderView> ClearOrdersOf(Match match, SideId? side)
    {
        if (side is not SideId viewer || !match.HasFills)
        {
            return [];
        }

        List<ClearOrderView> orders = [];
        HashSet<ClearOrderView> known = [];
        foreach (UnitState unit in match.Units)
        {
            if (!unit.IsAlive || !match.AreAllies(viewer, unit.Side))
            {
                continue;
            }

            if (match.ClearErrandOf(unit.Id) is ClearErrand errand)
            {
                Add(new ClearOrderView(errand.Target, errand.Area));
            }

            foreach (QueuedOrder queued in unit.Queue.Entries)
            {
                if (queued.Kind is UnitOrderKind.Clear or UnitOrderKind.TakeApart)
                {
                    Add(new ClearOrderView(queued.Target, queued.Area));
                }
            }
        }

        return [.. orders];

        void Add(ClearOrderView order)
        {
            if (known.Add(order))
            {
                orders.Add(order);
            }
        }
    }
}
