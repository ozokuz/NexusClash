using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>What one Worker does for a Map event. Each kind is kept in a list in the order of their ids.</summary>
internal interface IEventErrand
{
    EntityId Unit { get; }

    SideId Side { get; }
}

/// <summary>Finds errands in their lists.</summary>
internal static class EventErrands
{
    /// <summary>Where the errand of <paramref name="unit"/> is; negative when it has none. Every Unit is asked about each tick and in each view, so it doesn't go through them all.</summary>
    public static int IndexOf<T>(this List<T> errands, EntityId unit)
        where T : struct, IEventErrand
    {
        int low = 0;
        int high = errands.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int order = errands[middle].Unit.CompareTo(unit);
            if (order == 0)
            {
                return middle;
            }

            (low, high) = order < 0 ? (middle + 1, high) : (low, middle - 1);
        }

        return -1;
    }
}
