using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Combat;

/// <summary>Whether a Combat robot's target is still there.</summary>
public enum TargetStatus
{
    /// <summary>No target.</summary>
    None = 0,

    /// <summary>The target is alive.</summary>
    Live = 1,

    /// <summary>The target was destroyed while the robot attacked it.</summary>
    Destroyed = 2,
}

/// <summary>A Combat robot's target by entity id; a destroyed target stays named, so it differs from no target.</summary>
public readonly record struct CombatTarget(EntityId Id, TargetStatus Status)
{
    public static CombatTarget None => default;

    public static CombatTarget Live(EntityId id) => new(id, TargetStatus.Live);

    public bool IsLive => Status == TargetStatus.Live;
}
