using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>A Robot's gameplay values: build cost and time, HP, size, movement, sight, gathering and combat.</summary>
public sealed record RobotRecord
{
    public required DefinitionId Id { get; init; }
    public GoodAmounts BuildCost { get; init; } = [];
    public float BuildSeconds { get; init; }
    public int MaxHp { get; init; }
    public float Speed { get; init; }
    public float SightRange { get; init; }
    public int CarryCapacity { get; init; }
    public float FillSeconds { get; init; }
    public float UnloadSeconds { get; init; }
    public int WeaponDamage { get; init; }
    public float AttackInterval { get; init; }
    public float AttackRange { get; init; }
    public int MagazineCapacity { get; init; }

    /// <summary>The Good its weapon fires and its Magazine holds; needed by a Robot with a Magazine.</summary>
    public DefinitionId? WeaponGood { get; init; }
    public float InteractionReach { get; init; }

    /// <summary>True for a Worker: it gathers, delivers, builds and fights in melee.</summary>
    public bool IsWorker { get; init; }

    /// <summary>Its radius for avoidance, picking and reach, in metres.</summary>
    public float Radius { get; init; } = 0.25f;

    /// <summary>Its height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    public float Height { get; init; } = 1.4f;
}
