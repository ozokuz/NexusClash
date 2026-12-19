using NexusClash.Data;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    /// <summary>A Robot in a keyframe (ADR 0009): health and place, movement, its Worker or Combat robot state and its Order queue.</summary>
    internal sealed record Keyframe(
        EntityKeyframe Entity,
        RobotType Type,
        float MoveSpeed,
        int MagazineCapacity,
        MoveToTarget.Keyframe? Mover,
        WorkerBehavior.Keyframe? Worker,
        CombatRobotLogic.Keyframe? Combat,
        RobotOrderQueue.Keyframe OrderQueue);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        CaptureEntityKeyframe(),
        _robotType,
        _moveSpeed,
        _magazineCapacity,
        _mover?.CaptureKeyframe(),
        _workerBehavior?.CaptureKeyframe(match),
        _combatLogic?.CaptureKeyframe(match),
        OrderQueue.CaptureKeyframe(match));

    /// <summary>Lets go of what this Robot holds in other entities, before keyframe state is restored.</summary>
    internal void ReleaseForKeyframe() => _workerBehavior?.ReleaseAssignmentsForKeyframe();

    /// <summary>Puts this Robot back to <paramref name="keyframe"/>; every entity it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        RestoreEntityKeyframe(keyframe.Entity);
        _moveSpeed = keyframe.MoveSpeed;
        _magazineCapacity = keyframe.MagazineCapacity;
        _destructionNotified = false;
        if (keyframe.Mover != null)
        {
            _mover?.RestoreKeyframe(keyframe.Mover);
        }

        if (keyframe.Worker != null)
        {
            _workerBehavior?.RestoreKeyframe(keyframe.Worker, match);
        }

        if (keyframe.Combat != null)
        {
            _combatLogic?.RestoreKeyframe(keyframe.Combat, match);
        }

        OrderQueue.RestoreKeyframe(keyframe.OrderQueue, match);
    }
}
