using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Robot's gameplay values: build cost and time, HP, size, movement and sight, and what it can do.
/// Each ability is independent: a Robot may have any mix of them, or none.
/// </summary>
public sealed record RobotRecord
{
    public required DefinitionId Id { get; init; }
    public GoodAmounts BuildCost { get; init; } = [];
    public float BuildSeconds { get; init; }
    public int MaxHp { get; init; }
    public float Speed { get; init; }
    public float SightRange { get; init; }

    /// <summary>How it gathers Raw resources and delivers them; null when it can't.</summary>
    public GatheringRecord? Gathering { get; init; }

    /// <summary>True when it can work on Construction sites.</summary>
    public bool CanBuild { get; init; }

    /// <summary>Its weapon; null when it can't attack.</summary>
    public WeaponRecord? Weapon { get; init; }

    /// <summary>How close to an edge it must stand to gather, unload, build or Rearm, in metres.</summary>
    public float InteractionReach { get; init; }

    /// <summary>Its radius for avoidance, picking and reach, in metres.</summary>
    public float Radius { get; init; } = 0.25f;

    /// <summary>Its height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    public float Height { get; init; } = 1.4f;
}
