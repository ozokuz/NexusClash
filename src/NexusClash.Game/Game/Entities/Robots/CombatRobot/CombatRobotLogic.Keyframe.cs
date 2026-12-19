using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

public sealed partial class CombatRobotLogic
{
    /// <summary>A Combat robot's weapon, Magazine and orders in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(
        CombatRobotState State,
        int MagazineCapacity,
        int CurrentAmmo,
        int DamagePerShot,
        float ShotInterval,
        float WeaponRange,
        float RearmInteractionReach,
        float ShotCooldown,
        float RepathCooldown,
        KeyframeRef ExplicitTarget,
        KeyframeRef ResumeAttackTarget,
        KeyframeRef RearmFactory,
        string LastStatusNote,
        Vector3 AttackMovePoint,
        float AttackMoveStoppingDistance,
        bool AttackMoveHalted,
        bool AutoRearm);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        _state,
        _magazineCapacity,
        _currentAmmo,
        _damagePerShot,
        _shotInterval,
        _weaponRange,
        _rearmInteractionReach,
        _shotCooldown,
        _repathCooldown,
        match.RefOf(_explicitTarget),
        match.RefOf(_resumeAttackTarget),
        match.RefOf(_rearmFactory),
        _lastStatusNote,
        _attackMovePoint,
        _attackMoveStoppingDistance,
        _attackMoveHalted,
        _autoRearm);

    /// <summary>Puts the Combat robot back to <paramref name="keyframe"/>; the entities it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        _state = keyframe.State;
        _magazineCapacity = keyframe.MagazineCapacity;
        _currentAmmo = keyframe.CurrentAmmo;
        _damagePerShot = keyframe.DamagePerShot;
        _shotInterval = keyframe.ShotInterval;
        _weaponRange = keyframe.WeaponRange;
        _rearmInteractionReach = keyframe.RearmInteractionReach;
        _shotCooldown = keyframe.ShotCooldown;
        _repathCooldown = keyframe.RepathCooldown;
        _explicitTarget = match.Resolve<SideEntity>(keyframe.ExplicitTarget);
        _resumeAttackTarget = match.Resolve<SideEntity>(keyframe.ResumeAttackTarget);
        _rearmFactory = match.Resolve<Building>(keyframe.RearmFactory);
        _lastStatusNote = keyframe.LastStatusNote;
        _attackMovePoint = keyframe.AttackMovePoint;
        _attackMoveStoppingDistance = keyframe.AttackMoveStoppingDistance;
        _attackMoveHalted = keyframe.AttackMoveHalted;
        _autoRearm = keyframe.AutoRearm;
        AmmoChanged?.Invoke(this);
    }
}
