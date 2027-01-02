using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Movement;

/// <summary>
/// Moves one Unit along a path from the match's <see cref="IPathfinder"/> inside the tick (ADR
/// 0009, ADR 0012). The path is queried when an Order is given, kept here and walked waypoint by
/// waypoint; it is queried again when the navigation version moves, and from where the Unit
/// stands when other Units pushed it somewhere its next waypoint is behind an obstacle. Each tick's
/// path velocity is bent around other Units by <see cref="UnitAvoidance"/> before the Unit moves.
/// Avoidance priorities come as the match rules' 0..99 numbers (lower = higher precedence) and map
/// onto 0..1 (higher = higher precedence): moving 40 → 0.60, idle 60 → 0.40.
/// </summary>
public sealed partial class UnitMover
{
    private const float AngularSpeedRadians = (float)(2 * SimMath.Pi);

    /// <summary>A waypoint this close is reached whatever lies beyond it, in metres (a path found from where the Unit stands starts there).</summary>
    private const float StandingOnWaypoint = 0.05f;

    /// <summary>A path that turns less than this at a waypoint (the squared gap between unit headings) runs straight on through it.</summary>
    private const float StraightOnSquared = 0.0001f;

    /// <summary>Slack past a move's stopping distance within which the Unit has arrived, in metres.</summary>
    internal const float ArrivalTolerance = 0.05f;

    private readonly UnitState _owner;
    private readonly AvoidanceAgent _agent = new();
    private bool _isMoving;
    private Vector3 _destination;
    private float _stoppingDistance = 0.5f;
    private bool _navigationEnabled = true;
    private Vector3[] _path = [];
    private int _waypointIndex;
    private int _pathNavigationVersion;
    private int _lastSeenNavigationVersion;
    private float _avoidancePriority;
    private bool _isSteppingAside;
    private bool _hasStepped;

    internal UnitMover(UnitState owner)
    {
        _owner = owner;
    }

    public bool IsMoving => _isMoving;

    /// <summary>
    /// True once avoidance has resolved a step of the current move, so <see cref="Velocity"/> is
    /// this move's: until then it still holds the standstill the move began from.
    /// </summary>
    public bool HasStepped => _isMoving && _hasStepped;

    /// <summary>True while walking a short way aside for a teammate that needs the space, not on an Order (#53).</summary>
    public bool IsSteppingAside => _isMoving && _isSteppingAside;

    /// <summary>Where the current move ends, snapped onto the navmesh.</summary>
    public Vector3 Destination => _destination;

    public float StoppingDistance => _stoppingDistance;

    /// <summary>False once the Unit fell: it no longer moves or takes moves.</summary>
    public bool NavigationEnabled => _navigationEnabled;

    /// <summary>True while moving along a path.</summary>
    public bool HasActivePath => _isMoving && _path.Length > 0;

    /// <summary>The path being walked, from where the Order was given to the destination.</summary>
    public IReadOnlyList<Vector3> Path => _path;

    public int WaypointIndex => _waypointIndex;

    /// <summary>The navigation version the path was found on; the path is found again when it moves.</summary>
    public int PathNavigationVersion => _pathNavigationVersion;

    /// <summary>The waypoints still ahead, next first, ending at the destination; empty when not moving along a path.</summary>
    public IReadOnlyList<Vector3> RemainingPath =>
        HasActivePath && _waypointIndex < _path.Length
            ? new ArraySegment<Vector3>(_path, _waypointIndex, _path.Length - _waypointIndex)
            : Array.Empty<Vector3>(); // Not `[]`: as the other branch's type that is a default ArraySegment, which throws when enumerated.

    /// <summary>This Unit's avoidance priority now, 0..1: higher makes way less.</summary>
    public float AvoidancePriority => _avoidancePriority;

    /// <summary>The velocity avoidance gave the Unit on the last tick, on the ground plane (x, z).</summary>
    public Vector2 Velocity => _agent.Velocity;

    /// <summary>Maps a 0..99 avoidance priority (lower = higher precedence) onto 0..1 (higher = higher precedence).</summary>
    public static float MapAvoidancePriority(int priority)
    {
        int clamped = SimMath.Clamp(priority, 0, 99);
        return SimMath.Clamp(1f - (clamped / 100f), 0f, 1f);
    }

    /// <summary>How far a destination is sampled onto the navmesh by default.</summary>
    public float SampleRadius => SimMath.Max(2f * _owner.Height, 1.5f);

    internal void Stop(Match match)
    {
        _isMoving = false;
        _isSteppingAside = false;
        _path = [];
        _waypointIndex = 0;
        _agent.Velocity = Vector2.Zero;
        _avoidancePriority = MapAvoidancePriority(match.Definitions.Rules.IdleAvoidancePriority);
    }

    /// <summary>Stops for good (the Unit died).</summary>
    internal void Disable(Match match)
    {
        _navigationEnabled = false;
        Stop(match);
    }

    /// <summary>The Unit didn't die after all: it can walk again once it is up.</summary>
    internal void Enable() => _navigationEnabled = true;

    internal void ResetPriority(Match match)
    {
        _avoidancePriority = MapAvoidancePriority(_isMoving
            ? match.Definitions.Rules.MovingAvoidancePriority
            : match.Definitions.Rules.IdleAvoidancePriority);
    }

    internal bool HasReachedDestination()
    {
        if (!_isMoving)
        {
            return true;
        }

        Vector3 position = _owner.Position;
        return FlatDistance(_destination, position) <= _stoppingDistance + ArrivalTolerance;
    }

    /// <summary>How far from the navmesh the Unit may stand and still find a way from there, for a destination that may lie <paramref name="sampleRadius"/> off it.</summary>
    internal float StartSampleRadius(float sampleRadius) => SimMath.Max(sampleRadius, 3f);

    /// <param name="waitsAtGates">True to go for a place that only shut gates keep it from: it walks as far as it can and waits there.</param>
    internal bool TryValidateDestination(Match match, Vector3 target, out Vector3 sampled, [NotNullWhen(true)] out Vector3[]? path, float maxSampleDistance = -1f, bool waitsAtGates = false)
    {
        sampled = target;
        path = null;
        if (!_navigationEnabled)
        {
            return false;
        }

        // A destination picked on (or given at) the wrong height would snap to whatever level's
        // navmesh lies closest in 3D; put it on the ground first.
        target.Y = match.GroundHeightAt(target);
        ushort closed = match.ClosedTo(_owner);
        float sampleRadius = maxSampleDistance > 0f ? maxSampleDistance : SampleRadius;
        if (!match.TrySampleNavMesh(target, sampleRadius, out Vector3 snappedTarget, closed)
            || !match.TrySampleNavMesh(_owner.Position, StartSampleRadius(sampleRadius), out Vector3 snappedStart, closed))
        {
            return false;
        }

        Vector3[] found = match.FindPath(_owner, snappedStart, snappedTarget);
        if (found.Length == 0)
        {
            return false;
        }

        Vector3 end = found[^1];
        if (FlatDistance(end, snappedTarget) > match.Definitions.Rules.PathEndpointTolerance
            && !(waitsAtGates && (closed & DotRecastPathfinder.KeeperFlags) != 0 && match.Pathfinder.FindPath(snappedStart, snappedTarget).IsComplete))
        {
            return false;
        }

        sampled = snappedTarget;
        path = found;
        return true;
    }

    internal bool TryMoveTo(Match match, Vector3 target, float stoppingDistance, float maxSampleDistance)
    {
        if (!TryValidateDestination(match, target, out Vector3 sampled, out Vector3[]? path, maxSampleDistance))
        {
            return false;
        }

        Follow(match, sampled, path, stoppingDistance);
        return true;
    }

    /// <summary>Walks along <paramref name="path"/> to <paramref name="destination"/> to make way for a teammate: <see cref="IsSteppingAside"/> until it stops.</summary>
    internal void StepAside(Match match, Vector3 destination, Vector3[] path, float stoppingDistance)
    {
        Follow(match, destination, path, stoppingDistance);
        _isSteppingAside = true;
    }

    internal bool TryMoveToValidated(Match match, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        if (path == null || path.Length == 0)
        {
            return false;
        }

        Follow(match, destination, path, stoppingDistance);
        return true;
    }

    /// <summary>
    /// The first half of a movement tick: stops a Unit that has arrived, finds the path again when
    /// the navigation version moved, and returns its avoidance agent with this tick's preferred
    /// velocity towards the next waypoint.
    /// </summary>
    internal AvoidanceAgent PrepareAvoidance(Match match)
    {
        int navigationVersion = match.Pathfinder.NavigationVersion;
        _lastSeenNavigationVersion = navigationVersion;
        _agent.Id = _owner.Id;
        _agent.Radius = _owner.Radius > 0f ? _owner.Radius : match.Definitions.Rules.FallbackUnitRadius;
        float pace = match.PaceOf(_owner);
        _agent.MaxSpeed = pace;
        _agent.Priority = _avoidancePriority;
        _agent.Team = match.TeamOf(match.WalksFor(_owner)).Index;
        _agent.PreferredVelocity = Vector2.Zero;
        _agent.IsMoving = false;
        _agent.PathLeft = null;
        _agent.IsHeldUp = false;
        _agent.IsRooted = _owner.Conditions.IsStunned || _owner.Hero is { IsStripping: true };
        Vector3 position = _owner.Position;
        _agent.Position = new Vector2(position.X, position.Z);
        if (_navigationEnabled && _owner.Forced.IsActive && PrepareForced(match))
        {
            _agent.IsRooted = false;
            return _agent;
        }

        if (!_navigationEnabled || _agent.IsRooted)
        {
            return _agent;
        }

        // Whoever stands, or only steps aside, goes after everybody with somewhere to be.
        _agent.PathLeft = float.MaxValue;
        if (!_isMoving)
        {
            return _agent;
        }

        _agent.IsHeldUp = IsHeldUp(match);
        if (HasReachedDestination())
        {
            Stop(match);
            return _agent;
        }

        if (IsHeldAtGate(match, position, navigationVersion))
        {
            return _agent;
        }

        if (navigationVersion != _pathNavigationVersion && match.IsTurnForNewPath(_owner.Id))
        {
            _pathNavigationVersion = navigationVersion;
            _path = match.FindPath(_owner, position, _destination);
            _waypointIndex = 0;
        }

        AdvanceWaypoints(match, position);
        if (IsWithinReachOfWaypoint(match, position) || !match.Pathfinder.IsStraightWalkable(position, NextTarget(), match.ClosedTo(_owner)))
        {
            // Pushed off its path (avoidance bent it round other Units), so the next waypoint is behind
            // an obstacle now. Or within reach of a corner with the way beyond it still out of sight, and
            // avoidance may let it no closer. Find the way on from where the Unit stands.
            _pathNavigationVersion = navigationVersion;
            _path = match.FindPath(_owner, position, _destination);
            _waypointIndex = 0;
            AdvanceWaypoints(match, position);
        }

        Vector3 next = AimPoint();
        Vector2 toNext = new(next.X - position.X, next.Z - position.Z);
        if (SimMath.LengthSquared(toNext) > 0.0001f)
        {
            Vector2 direction = FlatVectors.Normalized(toNext);
            pace *= match.WindFactorOf(_owner.Side, position, direction) * match.StormPaceOf(_owner);
            _agent.MaxSpeed = pace;
            _agent.PreferredVelocity = FlatVectors.Scale(direction, pace);
        }
        else
        {
            _agent.PreferredVelocity = Vector2.Zero;
        }

        _agent.IsMoving = true;
        if (!_isSteppingAside)
        {
            _agent.PathLeft = LengthLeft();
        }

        return _agent;
    }

    /// <summary>
    /// True when the last step of the current move went slower than the rules' held-up share of the Unit's pace. A move not yet
    /// stepped is not held up: its velocity is still the standstill it began from.
    /// </summary>
    internal bool IsHeldUp(Match match)
    {
        float heldUp = match.PaceOf(_owner) * match.Definitions.Rules.StepAsideHeldUpShare;
        return HasStepped && SimMath.LengthSquared(_agent.Velocity) < heldUp * heldUp;
    }

    /// <summary>How far it is, across the ground, from where the Unit stands through its remaining waypoints to its destination.</summary>
    private float LengthLeft()
    {
        Vector3 from = _owner.Position;
        float length = 0f;
        for (int i = _waypointIndex; i < _path.Length; i++)
        {
            length += FlatDistance(from, _path[i]);
            from = _path[i];
        }

        return length + FlatDistance(from, _destination);
    }

    /// <summary>True for one at the end of a path that leads only as far as a shut gate. It looks for a way again when the navmesh changes, as it does when the gate opens.</summary>
    private bool IsHeldAtGate(Match match, Vector3 position, int navigationVersion) =>
        navigationVersion == _pathNavigationVersion && (match.ClosedTo(_owner) & DotRecastPathfinder.KeeperFlags) != 0 && _path.Length > 0
        && FlatDistance(_path[^1], position) <= WaypointReach(match)
        && EndsShort(match);

    /// <summary>True for a path that leads only as near to the destination as anybody gets.</summary>
    private bool EndsShort(Match match) => FlatDistance(_path[^1], _destination) > SimMath.Max(WaypointReach(match), match.Definitions.Rules.PathEndpointTolerance);

    /// <summary>True for one on the move whose way was closed since it set out, and not by a gate that opens again: it would stand where its path ends for good.</summary>
    internal bool IsCutOff(Match match) => HasActivePath && (match.ClosedTo(_owner) & DotRecastPathfinder.KeeperFlags) == 0 && EndsShort(match);

    /// <summary>
    /// Ticks off the waypoints the Unit has reached. A waypoint is a corner round an obstacle, so it
    /// counts as reached once the Unit is within reach of it or past it, and only if the way on to the
    /// target after it is clear from where the Unit stands: a Unit beside the corner on the near
    /// side still has it to round. A corner on a footprint lies on its bare edge, which avoidance keeps
    /// the Unit's radius clear of, so the reach is measured from that radius out.
    /// </summary>
    private void AdvanceWaypoints(Match match, Vector3 position)
    {
        float reach = WaypointReach(match);
        while (_waypointIndex < _path.Length)
        {
            Vector3 corner = _path[_waypointIndex];
            Vector3 after = TargetAfter(_waypointIndex);
            float distance = FlatDistance(corner, position);
            bool reached = distance <= StandingOnWaypoint
                || ((distance <= reach || IsPast(position, corner, after)) && match.Pathfinder.IsStraightWalkable(position, after, match.ClosedTo(_owner)));
            if (!reached)
            {
                break;
            }

            _waypointIndex++;
        }
    }

    /// <summary>True when the Unit is close enough to its next waypoint for it to count as reached, given a clear way on from there.</summary>
    private bool IsWithinReachOfWaypoint(Match match, Vector3 position) =>
        _waypointIndex < _path.Length && FlatDistance(_path[_waypointIndex], position) <= WaypointReach(match);

    /// <summary>How close to a waypoint counts as reaching it: a corner on a footprint lies on its bare edge, which avoidance keeps the Unit's radius clear of.</summary>
    private float WaypointReach(Match match) => _agent.Radius + match.Definitions.Rules.WaypointReachDistance;

    /// <summary>
    /// True when <paramref name="position"/> lies beyond <paramref name="corner"/> on the way to
    /// <paramref name="after"/>: other Units pushed this one round the corner before it got within reach.
    /// </summary>
    private static bool IsPast(Vector3 position, Vector3 corner, Vector3 after)
    {
        Vector2 fromCorner = new(position.X - corner.X, position.Z - corner.Z);
        Vector2 onward = new(after.X - corner.X, after.Z - corner.Z);
        return FlatVectors.Dot(fromCorner, onward) > 0f;
    }

    /// <summary>
    /// Where the Unit steers for now: its next waypoint moved out by its radius on the outside of the
    /// turn the path makes there, else the destination. A corner round a footprint lies on its bare
    /// edge, which avoidance keeps the Unit's radius clear of, so the Unit aims where its centre can
    /// go: a radius out from a building's corner.
    /// </summary>
    private Vector3 AimPoint()
    {
        Vector3 corner = NextTarget();
        if (_waypointIndex == 0 || _waypointIndex >= _path.Length)
        {
            return corner;
        }

        Vector3 before = _path[_waypointIndex - 1];
        Vector3 after = TargetAfter(_waypointIndex);
        Vector2 inward = FlatVectors.Normalized(new Vector2(corner.X - before.X, corner.Z - before.Z));
        Vector2 onward = FlatVectors.Normalized(new Vector2(after.X - corner.X, after.Z - corner.Z));
        Vector2 outside = FlatVectors.Subtract(inward, onward);
        if (SimMath.LengthSquared(outside) < StraightOnSquared)
        {
            return corner;
        }

        Vector2 offset = FlatVectors.Scale(FlatVectors.Normalized(outside), _agent.Radius);
        return new Vector3(corner.X + offset.X, corner.Y, corner.Z + offset.Y);
    }

    /// <summary>The waypoint the Unit heads for now: the next one on its path, else the destination.</summary>
    private Vector3 NextTarget() => _waypointIndex < _path.Length ? _path[_waypointIndex] : _destination;

    private Vector3 TargetAfter(int waypoint) => waypoint + 1 < _path.Length ? _path[waypoint + 1] : _destination;

    /// <summary>
    /// The second half of a movement tick: moves the Unit by the velocity avoidance resolved,
    /// keeping it on the navmesh when avoidance bent it off its path.
    /// </summary>
    internal void ApplyAvoided(Match match, float tickSeconds)
    {
        if (!_navigationEnabled)
        {
            _agent.Velocity = Vector2.Zero;
            return;
        }

        if (_owner.Forced.IsActive)
        {
            ApplyForced(match, tickSeconds);
            return;
        }

        if (!_agent.IsMoving || !_isMoving)
        {
            ApplyShove(match, _agent.Velocity, tickSeconds);
            return;
        }

        _hasStepped = true;
        Vector2 velocity = _agent.Velocity;
        bool bent = velocity != _agent.PreferredVelocity;
        ApplyStep(match, velocity, tickSeconds, bent);
    }

    private void Follow(Match match, Vector3 destination, Vector3[]? path, float stoppingDistance)
    {
        _stoppingDistance = stoppingDistance;
        _isMoving = true;
        _isSteppingAside = false;
        _hasStepped = false;
        _destination = destination;
        _path = path ?? [];
        _waypointIndex = 0;
        _pathNavigationVersion = _lastSeenNavigationVersion;
        _avoidancePriority = MapAvoidancePriority(match.Definitions.Rules.MovingAvoidancePriority);
    }

    private void ApplyStep(Match match, Vector2 velocity, float dt, bool keepOnNavMesh)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (SimMath.LengthSquared(velocity) > 0.0001f)
        {
            Vector3 position = _owner.Position;
            Vector3 next = new(position.X + velocity.X * dt, position.Y, position.Z + velocity.Y * dt);
            if (keepOnNavMesh)
            {
                next = ClampToNavMesh(match, next);
            }

            next.Y = match.GroundHeightAt(next);
            _owner.Position = next;

            float targetYaw = (float)SimMath.Atan2(velocity.X, velocity.Y);
            float maxTurn = AngularSpeedRadians * dt;
            float currentYaw = _owner.Yaw;
            float deltaYaw = WrapAngle(targetYaw - currentYaw);
            float stepYaw = SimMath.Clamp(deltaYaw, -maxTurn, maxTurn);
            _owner.Yaw = currentYaw + stepYaw;
        }

        if (HasReachedDestination())
        {
            Stop(match);
        }
    }

    /// <summary>
    /// Moves a Unit that is standing still by the shove avoidance gave it, so it makes way for
    /// Units pressing into it. It stays on the navmesh and keeps facing the way it was.
    /// </summary>
    private void ApplyShove(Match match, Vector2 shove, float dt)
    {
        if (dt <= 0f || SimMath.LengthSquared(shove) <= 0.0001f)
        {
            return;
        }

        int steps = SimMath.Max(1, (int)SimMath.Ceiling(SimMath.Length(shove) * dt / LongestShove));
        float step = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector3 position = _owner.Position;
            Vector3 next = ClampToNavMesh(match, new Vector3(position.X + shove.X * step, position.Y, position.Z + shove.Y * step));
            next.Y = match.GroundHeightAt(next);
            _owner.Position = next;
        }
    }

    private Vector3 ClampToNavMesh(Match match, Vector3 position)
    {
        return match.Pathfinder.TryFindNearestPoint(position, out Vector3 closest, closed: match.ClosedTo(_owner))
            ? new Vector3(closest.X, position.Y, closest.Z)
            : position;
    }

    /// <summary><paramref name="angle"/> wrapped into [-π, π).</summary>
    private static float WrapAngle(float angle)
    {
        const float min = (float)-SimMath.Pi;
        const float range = (float)(2 * SimMath.Pi);
        float result = angle - (range * (float)SimMath.Floor((angle - min) / range));
        return result;
    }

    internal static float FlatDistance(Vector3 a, Vector3 b)
    {
        return SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));
    }

    /// <summary>How close <paramref name="point"/> comes, across the ground, to the segment from <paramref name="a"/> to <paramref name="b"/>.</summary>
    internal static float FlatDistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 p = new(point.X - a.X, point.Z - a.Z);
        Vector2 ab = new(b.X - a.X, b.Z - a.Z);
        float lengthSquared = SimMath.LengthSquared(ab);
        float t = lengthSquared > 0f ? SimMath.Clamp(FlatVectors.Dot(p, ab) / lengthSquared, 0f, 1f) : 0f;
        return SimMath.Length(FlatVectors.Subtract(p, FlatVectors.Scale(ab, t)));
    }

    /// <summary>How close <paramref name="point"/> comes, across the ground, to what is left of the move: from where the Unit stands through its remaining waypoints to its destination.</summary>
    internal float DistanceToRemainingPath(Vector3 point)
    {
        Vector3 from = _owner.Position;
        float nearest = float.MaxValue;
        foreach (Vector3 waypoint in RemainingPath)
        {
            nearest = SimMath.Min(nearest, FlatDistanceToSegment(point, from, waypoint));
            from = waypoint;
        }

        return SimMath.Min(nearest, FlatDistanceToSegment(point, from, _destination));
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isMoving);
        walker.Walk(ref _destination);
        walker.Walk(ref _stoppingDistance);
        walker.Walk(ref _navigationEnabled);
        int count = _path.Length;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _path = new Vector3[count];
        }

        for (int i = 0; i < count; i++)
        {
            walker.Walk(ref _path[i]);
        }

        walker.Walk(ref _waypointIndex);
        walker.Walk(ref _pathNavigationVersion);
        walker.Walk(ref _lastSeenNavigationVersion);
        walker.Walk(ref _avoidancePriority);
        walker.Walk(ref _isSteppingAside);
        walker.Walk(ref _hasStepped);
        Vector2 velocity = _agent.Velocity;
        float x = velocity.X;
        float y = velocity.Y;
        walker.Walk(ref x);
        walker.Walk(ref y);
        _agent.Velocity = new Vector2(x, y);
    }
}
