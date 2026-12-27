using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What moves Goods between the two ends of a link. The numbers travel over LAN and are kept in Resources: append only.</summary>
public enum LinkKind
{
    /// <summary>A crane at the edge of a Cliff, with a landing at its foot.</summary>
    Hoist = 1,

    /// <summary>A balloon between two masts.</summary>
    Balloon = 2,

    /// <summary>A pipe under the ground between two buildings.</summary>
    Pipe = 3,
}

/// <summary>
/// An end of a link: two buildings between which Goods move without anybody who walks and without a road. A hoist and a balloon go to and fro between two shelves (<see cref="ShelfRecord"/>) with a
/// load at a time, from where there is more to where there is less. A pipe lets one Good flow from the building beside its one end to the building beside its other.
/// </summary>
public sealed record LinkRecord
{
    public required LinkKind Kind { get; init; }

    /// <summary>How much goes at a time; through a pipe, in a second.</summary>
    public int Load { get; init; } = 1;

    /// <summary>How long a way there takes, however short it is, in seconds. A pipe takes no time.</summary>
    public float TripSeconds { get; init; }

    /// <summary>How fast what carries goes besides, in metres a second; 0 when the length of the way makes no difference.</summary>
    public float Speed { get; init; }

    /// <summary>How far apart the ends may be, in metres.</summary>
    public float Longest { get; init; }

    /// <summary>What a balloon can take in the air, and how long until the next one flies when it was shot down.</summary>
    public int MaxHp { get; init; }
    public int RefitSeconds { get; init; }

    /// <summary>How far from its middle a balloon is hit, in metres.</summary>
    public float BalloonRadius { get; init; }

    /// <summary>How long the trench of a pipe lies open for each metre of it.</summary>
    public float DigSecondsPerMetre { get; init; }

    /// <summary>What can go through a pipe: one of these. Empty for what carries anything.</summary>
    public ValueList<DefinitionId> Goods { get; init; } = [];

    /// <summary>The building at the foot of the Cliff that a hoist comes with; null for any other end, and for that building itself.</summary>
    public DefinitionId? Foot { get; init; }
}
