using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A place of an <see cref="EnvironmentRecord"/> that is worth moving for: a few pieces of one of its fills together, which a match puts on open
/// ground of its Map when everything else is there. What is special about it is in its fill and in this record, never in which place it is.
/// </summary>
public sealed record SpecialPlaceRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>What it is made of: one of the Environment's fills, but not the first, which covers the Map.</summary>
    public required DefinitionId Fill { get; init; }

    /// <summary>How many pieces stand there.</summary>
    public int Pieces { get; init; }

    /// <summary>What stands round those: pieces of another of its fills, such as Herbs round a hot spring; null for nothing.</summary>
    public DefinitionId? RoundFill { get; init; }

    /// <summary>How many of them.</summary>
    public int RoundPieces { get; init; }

    /// <summary>How many of it a Map has for each two Sides, as far as there is room. Every Side has about as far to the nearest of them.</summary>
    public int PerTwoSides { get; init; }

    /// <summary>The least way from it to an HQ, in metres.</summary>
    public float ClearOfHq { get; init; }

    /// <summary>Within how many metres of its middle nothing of what covers the Map stands from the start, nor comes back: a hot spring melts the snow round it. 0 where the place has to find open ground.</summary>
    public float ClearsWithin { get; init; }

    /// <summary>Who may wake when somebody takes it apart with care; null for nobody.</summary>
    public PlaceGuardRecord? Guard { get; init; }

    /// <summary>What lies there once all of it was taken apart with care; nothing when a piece of it was broken up.</summary>
    public GoodAmounts Find { get; init; } = [];

    /// <summary>How long that lies there.</summary>
    public float FindSeconds { get; init; }
}

/// <summary>A neutral guard of a place.</summary>
/// <param name="Unit">What it is.</param>
/// <param name="ChancePercent">How likely it is that it wakes, once for each place.</param>
/// <param name="Radius">How near somebody may come then, in metres.</param>
/// <param name="Reach">How far from the place it follows them, in metres.</param>
public sealed record PlaceGuardRecord(DefinitionId Unit, int ChancePercent, float Radius, float Reach);
