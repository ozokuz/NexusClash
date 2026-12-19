using Godot;

namespace NexusClash.Entities.Robots;

public sealed partial class MoveToTarget
{
    /// <summary>A Robot's movement in a keyframe (ADR 0009): order, path, waypoint and last velocity.</summary>
    internal sealed record Keyframe(
        int MovingAvoidancePriority,
        int IdleAvoidancePriority,
        bool IsMoving,
        Vector3 CurrentDestination,
        float MoveSpeed,
        float StoppingDistance,
        float AngularSpeedDegrees,
        bool NavigationEnabled,
        Vector3[] Path,
        int WaypointIndex,
        int PathNavigationVersion,
        int LastSeenNavigationVersion,
        float AvoidancePriority,
        Vector2 Velocity);

    internal Keyframe CaptureKeyframe() => new(
        movingAvoidancePriority,
        idleAvoidancePriority,
        isMoving,
        currentDestination,
        moveSpeed,
        stoppingDistance,
        angularSpeedDegrees,
        navigationEnabled,
        (Vector3[])path.Clone(),
        waypointIndex,
        pathNavigationVersion,
        lastSeenNavigationVersion,
        avoidancePriority,
        avoidanceAgent.Velocity);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        movingAvoidancePriority = keyframe.MovingAvoidancePriority;
        idleAvoidancePriority = keyframe.IdleAvoidancePriority;
        isMoving = keyframe.IsMoving;
        currentDestination = keyframe.CurrentDestination;
        SetSpeed(keyframe.MoveSpeed);
        moveSpeed = keyframe.MoveSpeed;
        stoppingDistance = keyframe.StoppingDistance;
        angularSpeedDegrees = keyframe.AngularSpeedDegrees;
        navigationEnabled = keyframe.NavigationEnabled;
        path = (Vector3[])keyframe.Path.Clone();
        waypointIndex = keyframe.WaypointIndex;
        pathNavigationVersion = keyframe.PathNavigationVersion;
        lastSeenNavigationVersion = keyframe.LastSeenNavigationVersion;
        avoidancePriority = keyframe.AvoidancePriority;
        avoidanceAgent.Velocity = keyframe.Velocity;
        avoidanceAgent.PreferredVelocity = Vector2.Zero;
        avoidanceAgent.IsMoving = false;
        hasPreviousTransform = false;
        if (visuals != null)
        {
            visuals.Transform = Transform3D.Identity;
        }
    }
}
