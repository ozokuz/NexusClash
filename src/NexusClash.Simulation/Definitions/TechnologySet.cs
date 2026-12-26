using System.Numerics;

namespace NexusClash.Simulation.Definitions;

/// <summary>Some technologies of one <see cref="ResearchTree"/>, by their numbers there. A plain value: it is compared, copied and sent as one number.</summary>
public readonly record struct TechnologySet(ulong Bits)
{
    /// <summary>How many technologies a tree can have.</summary>
    public const int Most = 64;

    public int Count => BitOperations.PopCount(Bits);

    public bool IsEmpty => Bits == 0;

    public bool Contains(int number) => (Bits >> number & 1) != 0;

    public TechnologySet With(int number) => new(Bits | 1ul << number);

    public TechnologySet Without(int number) => new(Bits & ~(1ul << number));

    /// <summary>Those in both.</summary>
    public TechnologySet And(TechnologySet other) => new(Bits & other.Bits);

    /// <summary>Those in either.</summary>
    public TechnologySet Or(TechnologySet other) => new(Bits | other.Bits);

    /// <summary>Those here that aren't in <paramref name="other"/>.</summary>
    public TechnologySet Except(TechnologySet other) => new(Bits & ~other.Bits);
}
