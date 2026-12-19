using NexusClash.Data;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    /// <summary>
    /// A Robot view in a keyframe (ADR 0009): health and place, and its Combat robot part, which
    /// still runs on the node until #17. The match keyframes the Robot's movement, Worker job and
    /// Order queue itself.
    /// </summary>
    internal sealed record Keyframe(
        EntityKeyframe Entity,
        RobotType Type,
        float MoveSpeed,
        int MagazineCapacity,
        CombatRobotLogic.Keyframe? Combat);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        CaptureEntityKeyframe(),
        _robotType,
        _moveSpeed,
        _magazineCapacity,
        _combatLogic?.CaptureKeyframe(match));

    /// <summary>Lets go of what this Robot holds in other entities, before keyframe state is restored.</summary>
    internal void ReleaseForKeyframe()
    {
    }

    /// <summary>Puts this Robot back to <paramref name="keyframe"/>; every entity it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        RestoreEntityKeyframe(keyframe.Entity);
        _moveSpeed = keyframe.MoveSpeed;
        _magazineCapacity = keyframe.MagazineCapacity;
        _destructionNotified = false;
        if (keyframe.Combat != null)
        {
            _combatLogic?.RestoreKeyframe(keyframe.Combat, match);
        }

        if (SimulationState is Simulation.Robots.RobotState state)
        {
            SyncView(state);
        }
    }
}
