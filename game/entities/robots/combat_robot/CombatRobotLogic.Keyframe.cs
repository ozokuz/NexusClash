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
        state,
        magazineCapacity,
        currentAmmo,
        damagePerShot,
        shotInterval,
        weaponRange,
        rearmInteractionReach,
        shotCooldown,
        repathCooldown,
        match.RefOf(explicitTarget),
        match.RefOf(resumeAttackTarget),
        match.RefOf(rearmFactory),
        lastStatusNote,
        attackMovePoint,
        attackMoveStoppingDistance,
        attackMoveHalted,
        autoRearm);

    /// <summary>Puts the Combat robot back to <paramref name="keyframe"/>; the entities it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        state = keyframe.State;
        magazineCapacity = keyframe.MagazineCapacity;
        currentAmmo = keyframe.CurrentAmmo;
        damagePerShot = keyframe.DamagePerShot;
        shotInterval = keyframe.ShotInterval;
        weaponRange = keyframe.WeaponRange;
        rearmInteractionReach = keyframe.RearmInteractionReach;
        shotCooldown = keyframe.ShotCooldown;
        repathCooldown = keyframe.RepathCooldown;
        explicitTarget = match.Resolve<SideEntity>(keyframe.ExplicitTarget);
        resumeAttackTarget = match.Resolve<SideEntity>(keyframe.ResumeAttackTarget);
        rearmFactory = match.Resolve<Building>(keyframe.RearmFactory);
        lastStatusNote = keyframe.LastStatusNote;
        attackMovePoint = keyframe.AttackMovePoint;
        attackMoveStoppingDistance = keyframe.AttackMoveStoppingDistance;
        attackMoveHalted = keyframe.AttackMoveHalted;
        autoRearm = keyframe.AutoRearm;
        AmmoChanged?.Invoke(this);
    }
}
