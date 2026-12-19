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
        _movingAvoidancePriority,
        _idleAvoidancePriority,
        _isMoving,
        _currentDestination,
        _moveSpeed,
        _stoppingDistance,
        _angularSpeedDegrees,
        _navigationEnabled,
        (Vector3[])_path.Clone(),
        _waypointIndex,
        _pathNavigationVersion,
        _lastSeenNavigationVersion,
        _avoidancePriority,
        _avoidanceAgent.Velocity);

    internal void RestoreKeyframe(Keyframe keyframe)
    {
        _movingAvoidancePriority = keyframe.MovingAvoidancePriority;
        _idleAvoidancePriority = keyframe.IdleAvoidancePriority;
        _isMoving = keyframe.IsMoving;
        _currentDestination = keyframe.CurrentDestination;
        SetSpeed(keyframe.MoveSpeed);
        _moveSpeed = keyframe.MoveSpeed;
        _stoppingDistance = keyframe.StoppingDistance;
        _angularSpeedDegrees = keyframe.AngularSpeedDegrees;
        _navigationEnabled = keyframe.NavigationEnabled;
        _path = (Vector3[])keyframe.Path.Clone();
        _waypointIndex = keyframe.WaypointIndex;
        _pathNavigationVersion = keyframe.PathNavigationVersion;
        _lastSeenNavigationVersion = keyframe.LastSeenNavigationVersion;
        _avoidancePriority = keyframe.AvoidancePriority;
        _avoidanceAgent.Velocity = keyframe.Velocity;
        _avoidanceAgent.PreferredVelocity = Vector2.Zero;
        _avoidanceAgent.IsMoving = false;
        _hasPreviousTransform = false;
        if (_visuals != null)
        {
            _visuals.Transform = Transform3D.Identity;
        }
    }
}
