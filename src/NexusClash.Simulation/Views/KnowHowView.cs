using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What everyone who sees a building sees of the ways of working that research opened. A building without any of them has none.</summary>
public sealed record KnowHowView
{
    /// <summary>The building it shares one crew with; none when it has its own. The same sign hangs at both.</summary>
    public EntityId Partner { get; init; }

    /// <summary>True while that crew is over there.</summary>
    public bool RestsForPartner { get; init; }

    /// <summary>How long until a pit falls in that nothing holds up; null while something does, and for any other building.</summary>
    public int? SecondsToFallIn { get; init; }
}
