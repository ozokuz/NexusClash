using System.Collections.Generic;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>When a Bot gets round to each thing it saw: some time later, as a player would, or never. It draws that once for each.</summary>
internal sealed class Delays<TKey>
    where TKey : notnull
{
    private readonly MatchRandom _random;
    private readonly Dictionary<TKey, double> _due = [];

    public Delays(MatchRandom random) => _random = random;

    /// <summary>When it gets round to <paramref name="key"/>, which it sees for the first time now or saw before. Never for one in so many: it gets to <paramref name="perMille"/> of a thousand.</summary>
    public double DueAt(TKey key, double now, int leastSeconds, int mostSeconds, int perMille = 1000)
    {
        if (!_due.TryGetValue(key, out double due))
        {
            bool misses = _random.Next(0, 1000) >= perMille;
            due = now + leastSeconds + (_random.NextDouble() * SimMath.Max(0, mostSeconds - leastSeconds));
            due = misses ? double.PositiveInfinity : due;
            _due.Add(key, due);
        }

        return due;
    }

    public bool IsDue(TKey key, double now, int leastSeconds, int mostSeconds, int perMille = 1000) => now >= DueAt(key, now, leastSeconds, mostSeconds, perMille);

    /// <summary>True when it saw <paramref name="key"/> before and never gets round to it.</summary>
    public bool IsMissed(TKey key) => _due.TryGetValue(key, out double due) && double.IsPositiveInfinity(due);

    /// <summary>Is done with <paramref name="key"/>.</summary>
    public void Never(TKey key) => _due[key] = double.PositiveInfinity;

    /// <summary>Draws anew the next time it sees <paramref name="key"/>.</summary>
    public void Forget(TKey key) => _due.Remove(key);
}
