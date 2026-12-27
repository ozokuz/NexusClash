using System;
using System.IO;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>Walks for what contests and their views are made of, so that one function writes, reads and sends each.</summary>
internal static class EventWalks
{
    /// <summary>More entries than any contest has: a packet that claims more is broken.</summary>
    private const int MostEntries = 1024;

    public static void Walk(this IStateWalker walker, ref SideId side)
    {
        int value = (int)side;
        walker.Walk(ref value);
        side = (SideId)value;
    }

    public static void Walk(this IStateWalker walker, ref Credits credits)
    {
        long hundredths = credits.Hundredths;
        walker.Walk(ref hundredths);
        credits = new Credits(hundredths);
    }

    public static void Walk(this IStateWalker walker, ref EntityId id)
    {
        int value = id.Value;
        walker.Walk(ref value);
        id = new EntityId(value);
    }

    /// <summary>Each of <paramref name="all"/> through <paramref name="walk"/>, which gets the default when reading; returns what was read.</summary>
    public static ValueList<T> WalkAll<T>(this IStateWalker walker, ValueList<T>? all, Func<T?, T> walk)
    {
        int count = all?.Count ?? 0;
        walker.Walk(ref count);
        if (count is < 0 or > MostEntries)
        {
            throw new InvalidDataException("A list of a Map event is longer than any can be.");
        }

        var walked = new T[count];
        for (int i = 0; i < count; i++)
        {
            walked[i] = walk(walker.IsReading ? default : all![i]);
        }

        return [.. walked];
    }
}
