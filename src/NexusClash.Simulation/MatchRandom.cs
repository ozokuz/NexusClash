namespace NexusClash.Simulation;

/// <summary>
/// The match's only source of gameplay randomness (ADR 0009): a SplitMix64 stream seeded from the
/// Map seed, so the same Map seed and orders give the same match. Cosmetic randomness such as
/// tracer offsets must use its own generator so it never shifts gameplay draws.
/// </summary>
public sealed class MatchRandom
{
    private const ulong SeedSalt = 0x6D61746368524E47UL;

    private ulong _state;

    /// <summary>Starts the stream for a match on the Map with <paramref name="seed"/>.</summary>
    public MatchRandom(int seed)
    {
        _state = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) ^ SeedSalt;
    }

    /// <summary>The generator's whole state; the state hash covers it.</summary>
    public ulong State => _state;

    /// <summary>Puts the generator back to <paramref name="restored"/>, a <see cref="State"/> read earlier.</summary>
    public void Restore(ulong restored) => _state = restored;

    /// <summary>The next 64 uniformly random bits.</summary>
    public ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        ulong z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>A uniform double in [0, 1).</summary>
    public double NextDouble()
    {
        return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
    }
}
