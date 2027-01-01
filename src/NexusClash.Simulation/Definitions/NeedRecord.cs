using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One thing the Units of a Faction want in a match of a mode with people. What it is and when it counts is all here, so a Faction can want something nobody
/// else does with data alone. Rules and screens ask for the <see cref="Kind"/>, never for who the Side is; how much of it a Side has is counted in
/// <c>Match.NeedOf</c>.
/// </summary>
public sealed record NeedRecord(NeedKind Kind)
{
    /// <summary>The Goods that do for it, the best first; a Unit uses one of these amounts each time. Empty for a kind that takes no Goods.</summary>
    public ValueList<GoodAmount> Choices { get; init; } = [];

    /// <summary>The Tier from which on they want it; null for from the start.</summary>
    public DefinitionId? FromTier { get; init; }

    /// <summary>How long one of the <see cref="Choices"/> lasts, in seconds; 0 for a kind without a time of its own.</summary>
    public int Seconds { get; init; }

    /// <summary>How long after that a Unit counts as going without, in seconds: the time it has to get to the next.</summary>
    public int GraceSeconds { get; init; }

    /// <summary>With how much of that time left a Unit takes the next one where it happens to be, in percent.</summary>
    public int EarlyPercent { get; init; }

    /// <summary>From what share of its Units that go without the Side's mood is a step lower, in percent; 0 for from the first one on.</summary>
    public int MissingPercent { get; init; }

    /// <summary>True when each whole Weather cycle without costs one step more.</summary>
    public bool AddsUp { get; init; }

    /// <summary>True for something nobody is happier for having: only going without counts for the mood.</summary>
    public bool IsTakenForGranted { get; init; }
}

/// <summary>What a Unit may want. Sent over LAN: append only. A new kind needs its line in <c>Match.NeedOf</c> and its words in the Faction's data in the game.</summary>
public enum NeedKind : byte
{
    None = 0,

    /// <summary>A meal.</summary>
    Food = 1,

    /// <summary>Somewhere with power to charge its battery at, in a Match mode with batteries.</summary>
    Charge = 2,

    /// <summary>A place inside for the Storm. What rain does to machines, it does to those who want this.</summary>
    DryPlace = 3,

    /// <summary>A Good used on it now and then at a building that keeps some for that (<see cref="BuildingRecord.CareBatch"/>), such as a Maintenance Kit.</summary>
    Care = 4,

    /// <summary>Air to breathe, in a world where people carry their own (<see cref="AirRecord"/>). Whoever wants it has a tank there.</summary>
    Air = 5,

    /// <summary>Warmth, in a world with cold (<see cref="WarmthRecord"/>). Whoever wants it loses HP in the Cold of a Storm, and its buildings freeze shut.</summary>
    Warmth = 6,
}
