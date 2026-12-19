using Godot;
using NexusClash.Match;

namespace NexusClash.Entities;

public abstract partial class SideEntity
{
    /// <summary>
    /// What every entity shares in a keyframe (ADR 0009): identity, health and where it stands. The
    /// place is kept as the node's own position, rotation and scale, not its global transform:
    /// writing a transform would make Godot re-derive the rotation from it, a rounding away from
    /// the rotation the simulation reads back.
    /// </summary>
    internal sealed record EntityKeyframe(
        int NetId,
        SideId Side,
        string DisplayName,
        int MaxHp,
        int CurrentHp,
        float SightRange,
        float SecondsSinceLastDamage,
        float HealRemainder,
        Vector3 Position,
        Vector3 Rotation,
        Vector3 Scale);

    internal EntityKeyframe CaptureEntityKeyframe() => new(
        netId,
        side,
        displayName,
        maxHp,
        currentHp,
        sightRange,
        secondsSinceLastDamage,
        healRemainder,
        Position,
        Rotation,
        Scale);

    /// <summary>Puts this entity back to <paramref name="keyframe"/>, alive.</summary>
    internal void RestoreEntityKeyframe(EntityKeyframe keyframe)
    {
        netId = keyframe.NetId;
        side = keyframe.Side;
        displayName = keyframe.DisplayName;
        maxHp = keyframe.MaxHp;
        currentHp = keyframe.CurrentHp;
        sightRange = keyframe.SightRange;
        secondsSinceLastDamage = keyframe.SecondsSinceLastDamage;
        healRemainder = keyframe.HealRemainder;
        hasDied = false;
        Scale = keyframe.Scale;
        Rotation = keyframe.Rotation;
        Position = keyframe.Position;
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }
}
