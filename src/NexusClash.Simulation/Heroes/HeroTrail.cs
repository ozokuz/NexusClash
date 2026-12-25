using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Heroes;

/// <summary>
/// The places a Hero was at lately (<see cref="Definitions.KnownWays"/>), one for each few metres it walked. No view holds
/// any of it: an enemy must not learn where the Hero was.
/// </summary>
public sealed class HeroTrail
{
    /// <summary>How far apart the places are, in metres. One it comes near again is only made new, so waiting or going to and fro adds none. How finely the way is kept, and no tuning: how far off it still counts is <see cref="Definitions.KnownWays.Radius"/>.</summary>
    private const float Step = 2.5f;

    private readonly List<Place> _places = [];

    public int Count => _places.Count;

    /// <summary>Lets <paramref name="tickSeconds"/> pass, then has the Hero be at <paramref name="at"/>, which counts for <paramref name="seconds"/>.</summary>
    internal void Advance(Vector3 at, float seconds, float tickSeconds)
    {
        bool isKnown = false;
        for (int i = _places.Count - 1; i >= 0; i--)
        {
            Place place = _places[i];
            place.SecondsLeft -= tickSeconds;
            if (UnitMover.FlatDistance(place.At, at) <= Step)
            {
                place.SecondsLeft = seconds;
                isKnown = true;
            }

            _places[i] = place;
            if (place.SecondsLeft <= 0f)
            {
                _places.RemoveAt(i);
            }
        }

        if (!isKnown)
        {
            _places.Add(new Place { At = at, SecondsLeft = seconds });
        }
    }

    /// <summary>True when it was within <paramref name="radius"/> of <paramref name="point"/>.</summary>
    internal bool IsNear(Vector3 point, float radius)
    {
        foreach (Place place in _places)
        {
            if (UnitMover.FlatDistance(place.At, point) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    internal void Walk(IStateWalker walker)
    {
        int count = _places.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _places.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            Place place = walker.IsReading ? default : _places[i];
            walker.Walk(ref place.At);
            walker.Walk(ref place.SecondsLeft);
            if (walker.IsReading)
            {
                _places.Add(place);
            }
        }
    }

    private struct Place
    {
        public Vector3 At;
        public float SecondsLeft;
    }
}
