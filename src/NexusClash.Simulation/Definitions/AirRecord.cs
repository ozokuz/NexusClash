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

    /// <summary>The building each Side with people starts with one of, at the nearest thing to gather that the air of its HQ doesn't reach; null for none.</summary>
    public DefinitionId? OpeningPost { get; init; }
}

/// <summary>A building that makes air out of a Good, one for each <paramref name="Seconds"/> in which somebody breathes there. Its In-tray keeps <paramref name="Batch"/> for each batch it is sized for.</summary>
public sealed record AirSupplyRecord(DefinitionId Good, int Seconds, int Batch);
