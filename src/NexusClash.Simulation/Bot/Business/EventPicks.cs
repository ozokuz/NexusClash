using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What a Bot draws once for each Map event and then sticks to, in every mode: when it gets round to it, and whether it betrays, trusts or does anything else there.</summary>
internal sealed class EventPicks(MatchRandom random)
{
    /// <summary>What every Bot asks about; what only one kind of Bot asks begins at <see cref="FirstOwn"/>.</summary>
    public const int Heeds = 0;
    public const int Betrays = 1;
    public const int Trusts = 2;
    public const int FirstOwn = 3;

    private readonly Dictionary<(EntityId Event, int What), int> _picks = [];

    /// <summary>One for each thing it could do at an event: when it gets round to that, or never.</summary>
    public Delays<(EntityId Event, int What)> Delays { get; } = new(random);

    /// <summary>Something it draws once for each event: a number from 0 up to <paramref name="end"/>.</summary>
    public int PickOf(EntityId id, int what, int end)
    {
        if (!_picks.TryGetValue((id, what), out int pick))
        {
            pick = random.Next(0, SimMath.Max(1, end));
            _picks.Add((id, what), pick);
        }

        // What it chose from may have grown shorter since.
        return SimMath.Min(pick, SimMath.Max(1, end) - 1);
    }

    /// <summary>Whether it does <paramref name="what"/> at this event: <paramref name="perMille"/> of a thousand do.</summary>
    public bool Dares(EntityId id, int what, int perMille) => PickOf(id, what, 1000) < perMille;

    /// <summary>True only the first time it is asked about <paramref name="what"/> at this event.</summary>
    public bool IsFirst(EntityId id, int what) => _picks.TryAdd((id, what), 0);

    /// <summary>The ground of the event that is nearest by <paramref name="metersTo"/>; null for one that is nowhere in particular.</summary>
    public static Vector3? NearestGround(MapEventsView events, MapEventView now, Func<Vector3, double> metersTo)
    {
        Vector3? nearest = null;
        double least = double.PositiveInfinity;
        foreach (int index in now.Grounds)
        {
            if (index < events.Grounds.Count && metersTo(events.Grounds[index].Position) is double meters && meters < least)
            {
                (nearest, least) = (events.Grounds[index].Position, meters);
            }
        }

        return nearest;
    }
}
