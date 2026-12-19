using System;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The generator's only source of randomness (ADR 0008): a SplitMix64 stream seeded from the Map
/// seed, so the same seed gives the same draws on every machine and .NET version.
/// </summary>
public sealed class MapRandom
{
    private ulong _state;

    public MapRandom(int seed)
    {
        _state = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ 0xD1B54A32D192ED03UL;
    }

    /// <summary>
    /// The seed for re-roll <paramref name="attempt"/> of <paramref name="mapSeed"/>. Attempt 0 is the
    /// Map seed itself; later attempts are derived from it, never from global randomness.
    /// </summary>
    public static int DeriveAttemptSeed(int mapSeed, int attempt)
    {
        if (attempt == 0)
        {
            return mapSeed;
        }

        ulong z = ((ulong)(uint)mapSeed << 32) ^ (uint)attempt;
        z = Mix(z + 0x9E3779B97F4A7C15UL);
        return (int)(uint)(z >> 32);
    }

    public ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        return Mix(_state);
    }

    /// <summary>A uniform double in [0, 1).</summary>
    public double NextDouble()
    {
        return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>A uniform integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)((long)maxExclusive - minInclusive);
        return (int)(minInclusive + (long)(NextUInt64() % range));
    }

    /// <summary>A uniform double in [<paramref name="min"/>, <paramref name="max"/>).</summary>
    public double Range(double min, double max)
    {
        return min + (max - min) * NextDouble();
    }

    public bool NextBool()
    {
        return (NextUInt64() & 1UL) == 1UL;
    }

    /// <summary>Picks one item of <paramref name="items"/> uniformly.</summary>
    public T Pick<T>(System.Collections.Generic.IReadOnlyList<T> items)
    {
        if (items.Count == 0)
        {
            throw new ArgumentException("Cannot pick from an empty list.", nameof(items));
        }

        return items[Next(0, items.Count)];
    }

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
