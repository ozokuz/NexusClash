namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The times of something that comes again and again to a place on the Map: when the first comes, how long from one to the next, how long
/// before each one everybody is told, and how long it stays. Two of them never overlap, their notice included.
/// </summary>
public sealed record EventTimesRecord
{
    /// <summary>When the first one comes, in seconds of match time.</summary>
    public int FirstAtSeconds { get; init; }

    /// <summary>How long from one to the next, in seconds.</summary>
    public int EverySeconds { get; init; }

    /// <summary>How long before it comes everybody is told where and what, in seconds. It isn't even drawn before that.</summary>
    public int NoticeSeconds { get; init; }

    /// <summary>How long it stays at most, in seconds.</summary>
    public int StaySeconds { get; init; }

    /// <summary>True when the times are possible, and each one is over before the next is announced.</summary>
    public bool IsSound => NoticeSeconds >= 0 && StaySeconds >= 1 && FirstAtSeconds >= NoticeSeconds && EverySeconds > NoticeSeconds + StaySeconds;

    /// <summary>The tick in which the one numbered <paramref name="round"/>, from 0, is drawn and announced.</summary>
    public long AnnouncedAt(int round) => ComesAt(round) - ((long)NoticeSeconds * TickRate.TicksPerSecond);

    /// <summary>The first tick in which the one numbered <paramref name="round"/> is there.</summary>
    public long ComesAt(int round) => (FirstAtSeconds + ((long)round * EverySeconds)) * TickRate.TicksPerSecond;

    /// <summary>The first tick in which it is gone at the latest.</summary>
    public long GoesAt(int round) => ComesAt(round) + ((long)StaySeconds * TickRate.TicksPerSecond);
}
