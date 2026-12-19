using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Navigation;
using NexusClash.Systems.Movement;
using NexusClash.World;

namespace NexusClash.Entities.Robots;

/// <summary>
/// Moves a Robot along a path from the match's <see cref="IPathfinder"/> inside the simulation tick
/// (ADR 0009, ADR 0012). The path is queried when an order is given, stored here and walked
/// waypoint by waypoint; the match re-paths it when navigation changes. The match bends each
/// tick's path velocity around other Robots with <see cref="RobotAvoidance"/>.
/// Unity's integer avoidancePriority (0..99, lower = higher precedence; 40 moving / 60 idle) maps
/// onto a 0..1 priority (higher = higher precedence; 0.60 moving / 0.40 idle).
/// </summary>
public sealed partial class MoveToTarget : Node
{
    public static int DefaultMovingPriority => MatchConfigSnapshot.GetDefault().MovingAvoidancePriority;
    public static int DefaultIdlePriority => MatchConfigSnapshot.GetDefault().IdleAvoidancePriority;
    private const float EndpointReachTolerance = 1.15f;
    /// <summary>How close a Robot gets to a waypoint before heading for the next (match_rules.tres).</summary>
    private static float WaypointReachDistance => MatchConfigSnapshot.GetDefault().WaypointReachDistance;

    [Export] private int _movingAvoidancePriority = -1;
    [Export] private int _idleAvoidancePriority = -1;
    /// <summary>The Robot's radius for avoidance and collisions, in metres.</summary>
    [Export] private float _radius = 0.45f;
    /// <summary>The Robot's height, which sets how far destinations are sampled onto the navmesh.</summary>
    [Export] private float _height = 1.4f;
    [Export] private Node3D _body = null!;
    /// <summary>The drawn part of the Robot, offset each frame to interpolate between ticks.</summary>
    [Export] private Node3D? _visuals;

    private readonly AvoidanceAgent _avoidanceAgent = new();
    private bool _isMoving;
    private Vector3 _currentDestination;
    private float _moveSpeed;
    private float _stoppingDistance = 0.5f;
    private float _angularSpeedDegrees = 360f;
    private bool _navigationEnabled = true;
    private Vector3[] _path = [];
    private int _waypointIndex;
    private int _pathNavigationVersion;
    private int _lastSeenNavigationVersion;
    private float _avoidancePriority = MapUnityAvoidancePriority(60);
    private Transform3D _previousTransform;
    private IPathfinder? _pathfinder;
    private bool _hasPreviousTransform;

    /// <summary>
    /// Ground height under a point, so the body follows stepped ground and Ramps rather than the
    /// navmesh's approximate height. Null keeps the body's height as it is.
    /// </summary>
    public Func<Vector3, float>? GroundHeight { get; set; }

    /// <summary>The pathfinder this Robot paths through: the one the match gave it, else its match's.</summary>
    public IPathfinder? Pathfinder
    {
        get => _pathfinder ??= MatchController.FindFor(Body)?.Pathfinder;
        set => _pathfinder = value;
    }

    /// <summary>The Robot's radius for avoidance and collisions, in metres.</summary>
    public float Radius => _radius;

    /// <summary>The Robot's height, in metres.</summary>
    public float Height => _height;
    public Node3D? Body => _body;
    public bool NavigationEnabled
    {
        get => _navigationEnabled;
        set
        {
            _navigationEnabled = value;
            if (!_navigationEnabled)
            {
                Stop();
            }
        }
    }
    public bool IsMoving => _isMoving;
    public Vector3 CurrentDestination => _currentDestination;
    public bool HasActivePath => _isMoving && _path.Length > 0;
    public int MovingAvoidancePriority => _movingAvoidancePriority >= 0 ? _movingAvoidancePriority : DefaultMovingPriority;
    public int IdleAvoidancePriority => _idleAvoidancePriority >= 0 ? _idleAvoidancePriority : DefaultIdlePriority;

    /// <summary>This Robot's avoidance priority now, 0..1: higher makes way less.</summary>
    public float AvoidancePriority => _avoidancePriority;

    /// <summary>The path being walked, from where the order was given to the destination.</summary>
    public IReadOnlyList<Vector3> Path => _path;

    /// <summary>The velocity avoidance gave the Robot on the last tick, on the ground plane (x, z).</summary>
    public Vector2 Velocity => _avoidanceAgent.Velocity;

    /// <summary>
    /// Maps Unity NavMeshAgent.avoidancePriority (0..99, lower = higher precedence)
    /// to a 0..1 priority (higher = higher precedence). Moving (40) -> 0.60, Idle (60) -> 0.40.
    /// </summary>
    public static float MapUnityAvoidancePriority(int unityPriority)
    {
        int clamped = Mathf.Clamp(unityPriority, 0, 99);
        return Mathf.Clamp(1f - (clamped / 100f), 0f, 1f);
    }

    public override void _Ready()
    {
        if (_movingAvoidancePriority < 0 || _idleAvoidancePriority < 0)
        {
            var defaults = MatchConfigSnapshot.GetDefault();
            if (_movingAvoidancePriority < 0)
            {
                _movingAvoidancePriority = defaults.MovingAvoidancePriority;
            }

            if (_idleAvoidancePriority < 0)
            {
                _idleAvoidancePriority = defaults.IdleAvoidancePriority;
            }
        }
        ConfigureAgent();
    }

    /// <summary>Remembers where the body is before a tick moves it, for drawing between ticks.</summary>
    public void BeginTick()
    {
        if (Body == null || !Body.IsInsideTree())
        {
            return;
        }

        _previousTransform = Body.GlobalTransform;
        _hasPreviousTransform = true;
    }

    /// <summary>
    /// Draws the body <paramref name="fraction"/> of the way from where it was before the last
    /// tick to where that tick left it. The body itself stays where the simulation put it.
    /// </summary>
    public void InterpolateDrawing(float fraction)
    {
        if (_visuals == null || Body == null || !Body.IsInsideTree())
        {
            return;
        }

        if (!_hasPreviousTransform)
        {
            _visuals.Transform = Transform3D.Identity;
            return;
        }

        Transform3D current = Body.GlobalTransform;
        Transform3D drawn = _previousTransform.InterpolateWith(current, Mathf.Clamp(fraction, 0f, 1f));
        _visuals.Transform = current.AffineInverse() * drawn;
    }

    /// <summary>
    /// The first half of a movement tick: stops a Robot that has arrived, re-paths one whose path
    /// predates navigation mesh <paramref name="navigationVersion"/>, and returns its avoidance
    /// agent with this tick's preferred velocity towards the next waypoint.
    /// </summary>
    public AvoidanceAgent PrepareAvoidance(int netId, int navigationVersion)
    {
        _lastSeenNavigationVersion = navigationVersion;
        _avoidanceAgent.NetId = netId;
        _avoidanceAgent.Radius = _radius > 0f ? _radius : MatchConfigSnapshot.GetDefault().FallbackRobotRadius;
        _avoidanceAgent.MaxSpeed = _moveSpeed;
        _avoidanceAgent.Priority = _avoidancePriority;
        _avoidanceAgent.PreferredVelocity = Vector2.Zero;
        _avoidanceAgent.IsMoving = false;
        if (Body == null || !Body.IsInsideTree())
        {
            return _avoidanceAgent;
        }

        Vector3 position = Body.GlobalPosition;
        _avoidanceAgent.Position = new Vector2(position.X, position.Z);
        if (!_navigationEnabled || !_isMoving)
        {
            return _avoidanceAgent;
        }

        if (HasReachedDestination())
        {
            StopAtDestination();
            return _avoidanceAgent;
        }

        if (navigationVersion != _pathNavigationVersion)
        {
            Repath(navigationVersion);
        }

        while (_waypointIndex < _path.Length && FlatDistance(_path[_waypointIndex], position) <= WaypointReachDistance)
        {
            _waypointIndex++;
        }

        Vector3 next = _waypointIndex < _path.Length ? _path[_waypointIndex] : _currentDestination;
        Vector2 toNext = new(next.X - position.X, next.Z - position.Z);
        _avoidanceAgent.PreferredVelocity = toNext.LengthSquared() > 0.0001f ? toNext.Normalized() * _moveSpeed : Vector2.Zero;
        _avoidanceAgent.IsMoving = true;
        return _avoidanceAgent;
    }

    /// <summary>
    /// The second half of a movement tick: moves the body by the velocity avoidance resolved,
    /// keeping it on the navigation mesh when avoidance bent it off its path.
    /// </summary>
    public void ApplyAvoidedMovement(float tickSeconds)
    {
        if (Body == null || !Body.IsInsideTree() || !_navigationEnabled)
        {
            _avoidanceAgent.Velocity = Vector2.Zero;
            return;
        }

        if (!_avoidanceAgent.IsMoving || !_isMoving)
        {
            ApplyShove(_avoidanceAgent.Velocity, tickSeconds);
            return;
        }

        Vector2 velocity = _avoidanceAgent.Velocity;
        bool bent = velocity != _avoidanceAgent.PreferredVelocity;
        ApplyMovementStep(new Vector3(velocity.X, 0f, velocity.Y), tickSeconds, bent);
    }

    /// <summary>Adds the order, path and last velocity to the match state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(_navigationEnabled);
        hasher.Add(_isMoving);
        hasher.Add(_currentDestination);
        hasher.Add(_stoppingDistance);
        hasher.Add(_avoidancePriority);
        hasher.Add(_avoidanceAgent.Velocity);
        hasher.Add(_pathNavigationVersion);
        hasher.Add(_waypointIndex);
        hasher.Add(_path.Length);
        foreach (Vector3 point in _path)
        {
            hasher.Add(point);
        }
    }

    private void Repath(int navigationVersion)
    {
        _pathNavigationVersion = navigationVersion;
        IPathfinder? pathfinder = Pathfinder;
        if (Body == null || pathfinder == null)
        {
            return;
        }

        _path = FindPath(pathfinder, Body.GlobalPosition, _currentDestination);
        _waypointIndex = 0;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.X - b.X, a.Z - b.Z).Length();
    }

    private void StopAtDestination()
    {
        _isMoving = false;
        _path = [];
        _waypointIndex = 0;
        _avoidanceAgent.Velocity = Vector2.Zero;
        ApplyAvoidancePriority(IdleAvoidancePriority);
    }

    private void ApplyMovementStep(Vector3 velocity, float dt, bool keepOnNavigationMesh)
    {
        if (Body == null || dt <= 0f)
        {
            return;
        }

        Vector3 flatVel = new(velocity.X, 0f, velocity.Z);
        if (flatVel.LengthSquared() > 0.0001f)
        {
            Vector3 nextPos = Body.GlobalPosition + flatVel * dt;
            if (keepOnNavigationMesh)
            {
                nextPos = ClampToNavigationMesh(nextPos);
            }

            if (GroundHeight != null)
            {
                nextPos.Y = GroundHeight(nextPos);
            }

            Body.GlobalPosition = nextPos;

            float targetYaw = Mathf.Atan2(flatVel.X, flatVel.Z);
            float maxTurn = Mathf.DegToRad(_angularSpeedDegrees) * dt;
            float currentYaw = Body.Rotation.Y;
            float deltaYaw = Mathf.Wrap(targetYaw - currentYaw, -Mathf.Pi, Mathf.Pi);
            float stepYaw = Mathf.Clamp(deltaYaw, -maxTurn, maxTurn);
            Body.Rotation = new Vector3(0f, currentYaw + stepYaw, 0f);
        }

        if (HasReachedDestination())
        {
            StopAtDestination();
        }
    }

    /// <summary>
    /// Moves a Robot that is standing still by the shove avoidance gave it, so it makes way for
    /// Robots pressing into it. It stays on the navigation mesh and keeps facing the way it was.
    /// </summary>
    private void ApplyShove(Vector2 shove, float tickSeconds)
    {
        if (Body == null || tickSeconds <= 0f || shove.LengthSquared() <= 0.0001f)
        {
            return;
        }

        Vector3 nextPos = ClampToNavigationMesh(Body.GlobalPosition + new Vector3(shove.X, 0f, shove.Y) * tickSeconds);
        if (GroundHeight != null)
        {
            nextPos.Y = GroundHeight(nextPos);
        }

        Body.GlobalPosition = nextPos;
    }

    /// <summary>Keeps a step that avoidance pushed off the path on the navigation mesh.</summary>
    private Vector3 ClampToNavigationMesh(Vector3 position)
    {
        IPathfinder? pathfinder = Pathfinder;
        if (pathfinder == null || !pathfinder.TryFindNearestPoint(position.ToNumerics(), out System.Numerics.Vector3 closest))
        {
            return position;
        }

        return new Vector3(closest.X, position.Y, closest.Z);
    }

    public void ConfigureAgent()
    {
        ApplyAvoidancePriority(_isMoving ? MovingAvoidancePriority : IdleAvoidancePriority);
    }

    public void ConfigurePriorities(int movingPriority, int idlePriority)
    {
        _movingAvoidancePriority = Mathf.Clamp(movingPriority, 0, 99);
        _idleAvoidancePriority = Mathf.Clamp(idlePriority, 0, 99);
        ApplyAvoidancePriority(_isMoving ? _movingAvoidancePriority : _idleAvoidancePriority);
    }

    public void SetSpeed(float speed)
    {
        _moveSpeed = Mathf.Max(0.1f, speed);
    }

    public float GetSampleRadius()
    {
        return Mathf.Max(2f * _height, 1.5f);
    }

    public bool TryValidateDestination(
        Vector3 targetPosition,
        out Vector3 sampledDestination,
        out Vector3[]? validPath,
        float maxSampleDistance = -1f)
    {
        sampledDestination = targetPosition;
        validPath = null;

        Node3D? parentBody = Body;
        IPathfinder? pathfinder = Pathfinder;
        if (!_navigationEnabled || parentBody == null || pathfinder == null)
        {
            return false;
        }

        // A destination picked on (or given at) the wrong height would snap to whatever level's
        // navmesh lies closest in 3D; put it on the ground first.
        if (GroundHeight != null)
        {
            targetPosition.Y = GroundHeight(targetPosition);
        }

        float sampleRadius = maxSampleDistance > 0f ? maxSampleDistance : GetSampleRadius();
        if (!TrySampleNavMesh(pathfinder, targetPosition, sampleRadius, out Vector3 snappedTarget))
        {
            return false;
        }

        Vector3 startPos = parentBody.IsInsideTree() ? parentBody.GlobalPosition : parentBody.Position;
        if (!TrySampleNavMesh(pathfinder, startPos, Mathf.Max(sampleRadius, 3f), out Vector3 snappedStart))
        {
            return false;
        }

        Vector3[] path = FindPath(pathfinder, snappedStart, snappedTarget);
        if (path.Length == 0)
        {
            return false;
        }

        Vector3 endPoint = path[^1];
        Vector2 endDelta = new(endPoint.X - snappedTarget.X, endPoint.Z - snappedTarget.Z);
        if (endDelta.Length() > EndpointReachTolerance)
        {
            return false;
        }

        sampledDestination = snappedTarget;
        validPath = path;
        return true;
    }

    /// <summary>
    /// The navmesh point nearest <paramref name="targetPosition"/>, when it lies within
    /// <paramref name="maxSampleDistance"/> across the ground; false without a pathfinder.
    /// </summary>
    public static bool TrySampleNavMesh(IPathfinder? pathfinder, Vector3 targetPosition, float maxSampleDistance, out Vector3 sampledPosition)
    {
        sampledPosition = targetPosition;
        if (pathfinder == null)
        {
            return false;
        }

        float vertical = Mathf.Max(maxSampleDistance, 2.5f);
        System.Numerics.Vector3 extents = new(maxSampleDistance, vertical, maxSampleDistance);
        if (!pathfinder.TryFindNearestPoint(targetPosition.ToNumerics(), out System.Numerics.Vector3 nearest, extents))
        {
            return false;
        }

        Vector3 closest = nearest.ToGodot();
        Vector2 flatDelta = new(closest.X - targetPosition.X, closest.Z - targetPosition.Z);
        if (flatDelta.Length() > maxSampleDistance)
        {
            return false;
        }

        sampledPosition = closest;
        return true;
    }

    /// <summary>The corners of the path from <paramref name="from"/> to <paramref name="to"/>; empty when there is none.</summary>
    public static Vector3[] FindPath(IPathfinder pathfinder, Vector3 from, Vector3 to)
    {
        IReadOnlyList<System.Numerics.Vector3> corners = pathfinder.FindPath(from.ToNumerics(), to.ToNumerics()).Corners;
        var path = new Vector3[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            path[i] = corners[i].ToGodot();
        }

        return path;
    }

    public bool TryMoveTo(Vector3 targetPosition, float stopDistance = 0.5f, float maxSampleDistance = -1f)
    {
        if (!TryValidateDestination(targetPosition, out Vector3 sampledDestination, out Vector3[]? validPath, maxSampleDistance))
        {
            return false;
        }

        ApplyValidatedPath(sampledDestination, validPath, stopDistance);
        return true;
    }

    public bool TryMoveToValidated(Vector3 sampledDestination, Vector3[]? validPath, float stopDistance = 0.5f)
    {
        if (validPath == null || validPath.Length == 0)
        {
            return false;
        }

        ApplyValidatedPath(sampledDestination, validPath, stopDistance);
        return true;
    }

    public void Stop()
    {
        _isMoving = false;
        _path = [];
        _waypointIndex = 0;
        _avoidanceAgent.Velocity = Vector2.Zero;
        ApplyAvoidancePriority(IdleAvoidancePriority);
    }

    public bool HasReachedDestination()
    {
        if (!_isMoving || Body == null)
        {
            return true;
        }

        Vector3 pos = Body.IsInsideTree() ? Body.GlobalPosition : Body.Position;
        Vector2 delta = new(_currentDestination.X - pos.X, _currentDestination.Z - pos.Z);
        return delta.Length() <= _stoppingDistance + 0.05f;
    }

    private void ApplyValidatedPath(Vector3 sampledDestination, Vector3[]? validPath, float stopDistance)
    {
        _stoppingDistance = stopDistance;
        _isMoving = true;
        _currentDestination = sampledDestination;
        _path = validPath ?? [];
        _waypointIndex = 0;
        _pathNavigationVersion = _lastSeenNavigationVersion;
        ApplyAvoidancePriority(MovingAvoidancePriority);
    }

    private void ApplyAvoidancePriority(int unityPriority)
    {
        _avoidancePriority = MapUnityAvoidancePriority(unityPriority);
    }
}
