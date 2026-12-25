namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What Heroes are in a Match mode with an economy: their building is paid for in Credits, everyone may see where they are and what they cast, and each
/// counts for more than a Worker where Sides race.
/// </summary>
public sealed record HeroRulesRecord
{
    /// <summary>What a Hero building costs, in place of its Goods.</summary>
    public int HomeCredits { get; init; }

    /// <summary>From when on it may be built, in seconds of match time.</summary>
    public int FromSeconds { get; init; }

    /// <summary>The cooldown of every support ability a Hero casts, in place of its own.</summary>
    public int SupportCooldownSeconds { get; init; }

    /// <summary>As how many Workers a Hero counts in a race and at a Trader.</summary>
    public int RaceWeight { get; init; }

    /// <summary>True when everyone sees where every Hero is.</summary>
    public bool AreSeenByAll { get; init; }

    /// <summary>True while nobody may build a Hero building yet.</summary>
    public bool IsTooEarly(long tick) => tick < (long)FromSeconds * TickRate.TicksPerSecond;
}
