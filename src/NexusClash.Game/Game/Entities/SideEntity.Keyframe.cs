using Godot;
using NexusClash.Simulation;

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
        _netId,
        _side,
        _displayName,
        _maxHp,
        _currentHp,
        _sightRange,
        _secondsSinceLastDamage,
        _healRemainder,
        Position,
        Rotation,
        Scale);

    /// <summary>Puts this entity back to <paramref name="keyframe"/>, alive.</summary>
    internal void RestoreEntityKeyframe(EntityKeyframe keyframe)
    {
        _netId = keyframe.NetId;
        _side = keyframe.Side;
        _displayName = keyframe.DisplayName;
        _maxHp = keyframe.MaxHp;
        _currentHp = keyframe.CurrentHp;
        _sightRange = keyframe.SightRange;
        _secondsSinceLastDamage = keyframe.SecondsSinceLastDamage;
        _healRemainder = keyframe.HealRemainder;
        _hasDied = false;
        Scale = keyframe.Scale;
        Rotation = keyframe.Rotation;
        Position = keyframe.Position;
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }
}
