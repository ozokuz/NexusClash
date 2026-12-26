namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The air of a world where people carry their own. Whoever has the need for it (<see cref="NeedKind.Air"/>) has a tank that empties outside and fills
/// inside a building or where a source covers the ground (<see cref="CoverRecord"/>). Whoever has no such need, such as a Robot, has no tank.
/// </summary>
public sealed record AirRecord
{
    /// <summary>The kind of cover that is air to breathe (<see cref="CoverKindRecord"/>).</summary>
    public required DefinitionId Kind { get; init; }

    /// <summary>How long a full tank lasts, and how long an empty one takes to fill, in seconds.</summary>
    public int TankSeconds { get; init; }
    public int FillSeconds { get; init; }

    /// <summary>How much more than the way back a Unit keeps in its tank before it turns round, in seconds.</summary>
    public int SpareSeconds { get; init; }

    /// <summary>What a minute with an empty tank takes off a Unit, in percent of its full HP.</summary>
    public int HarmPerMinute { get; init; }

    /// <summary>From what share of its tank on, in percent, the way to a job and back uses it up: such a job is given up, as it would never get anywhere.</summary>
    public int TooFarPercent { get; init; }

    /// <summary>How near the place it was sent to, in metres, somebody who turned back counts as still there when it is told to go on.</summary>
    public float ThereMetres { get; init; }

    /// <summary>At how many buildings with air, the nearest first, somebody looks for a way back.</summary>
    public int SourcesTried { get; init; } = 1;

    /// <summary>The building each Side with people starts with one of, at the nearest thing to gather that the air of its HQ doesn't reach; null for none.</summary>
    public DefinitionId? OpeningPost { get; init; }

    /// <summary>How far that stands from what is gathered there, at least and at most, in metres.</summary>
    public int PostFromMetres { get; init; }
    public int PostToMetres { get; init; }
}

/// <summary>A building that makes air out of a Good, one for each <paramref name="Seconds"/> in which somebody breathes there. Its In-tray keeps <paramref name="Batch"/> for each batch it is sized for.</summary>
public sealed record AirSupplyRecord(DefinitionId Good, int Seconds, int Batch);
