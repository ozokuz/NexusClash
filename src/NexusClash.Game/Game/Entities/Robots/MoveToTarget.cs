using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Entities.Robots;

/// <summary>
/// The movement part of a Robot view. The simulation's <see cref="RobotMover"/> owns the path and
/// moves the Robot inside the tick (ADR 0009, ADR 0012); this node forwards Orders to it by the
/// Robot's entity id, reads its state back, and draws the body between the last two ticks.
/// </summary>
public sealed partial class MoveToTarget : Node
{
    /// <summary>The Robot's radius for avoidance and collisions, in metres, before it joins a match.</summary>
    [Export] private float _radius = 0.45f;
    /// <summary>The Robot's height before it joins a match, in metres.</summary>
    [Export] private float _height = 1.4f;
    [Export] private Node3D _body = null!;
    /// <summary>The drawn part of the Robot, offset each frame to interpolate between ticks.</summary>
    [Export] private Node3D? _visuals;

    private Transform3D _previousTransform;
    private bool _hasPreviousTransform;
    private IPathfinder? _pathfinder;

    public static int DefaultMovingPriority => MatchConfigSnapshot.GetDefault().MovingAvoidancePriority;
    public static int DefaultIdlePriority => MatchConfigSnapshot.GetDefault().IdleAvoidancePriority;

    /// <summary>Ground height under a point, for drawing routes on the ground; null keeps a point's height.</summary>
    public Func<Vector3, float>? GroundHeight { get; set; }

    /// <summary>The pathfinder this Robot paths through: the one the match gave it, else its match's.</summary>
    public IPathfinder? Pathfinder
    {
        get => _pathfinder ??= MatchController.FindFor(Body)?.Pathfinder;
        set => _pathfinder = value;
    }

    public Node3D? Body => _body;

    private Robot? OwnerRobot => _body as Robot;

    private RobotState? State => OwnerRobot?.SimulationState;

    private RobotMover? Mover => State?.Mover;

    public float Radius => State?.Radius ?? _radius;
    public float Height => State?.Height ?? _height;

    /// <summary>False once the Robot died, while switched off, or for a LAN Guest's view of a Host Robot: it finds no path and takes no moves.</summary>
    public bool NavigationEnabled
    {
        get => Mover?.NavigationEnabled ?? false;
        set
        {
            if (OwnerRobot is Robot robot && robot.IsBound)
            {
                robot.Simulation!.SetNavigationEnabled(robot.Id, value);
            }
        }
    }

    public bool IsMoving => Mover?.IsMoving ?? false;
    public Vector3 CurrentDestination => Mover?.Destination.ToGodot() ?? Vector3.Zero;
    public bool HasActivePath => Mover?.HasActivePath ?? false;

    /// <summary>This Robot's avoidance priority now, 0..1: higher makes way less.</summary>
    public float AvoidancePriority => Mover?.AvoidancePriority ?? RobotMover.MapAvoidancePriority(DefaultIdlePriority);

    /// <summary>The path being walked, from where the Order was given to the destination.</summary>
    public IReadOnlyList<Vector3> Path => ToGodot(Mover?.Path);

    /// <summary>The waypoints still ahead on the path, next first, ending at the destination.</summary>
    public IReadOnlyList<Vector3> RemainingPath => ToGodot(Mover?.RemainingPath);

    /// <summary>The velocity avoidance gave the Robot on the last tick, on the ground plane (x, z).</summary>
    public Vector2 Velocity => Mover?.Velocity.ToGodot() ?? Vector2.Zero;

    /// <summary>Maps a 0..99 avoidance priority (lower = higher precedence) onto 0..1 (higher = higher precedence).</summary>
    public static float MapUnityAvoidancePriority(int unityPriority) => RobotMover.MapAvoidancePriority(unityPriority);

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

    /// <summary>Draws the body next frame where the simulation put it, without sliding from where it was (a teleport or restore).</summary>
    public void ForgetPreviousTransform() => _hasPreviousTransform = false;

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

    public void ConfigureAgent()
    {
    }

    public void ConfigurePriorities(int movingPriority, int idlePriority)
    {
    }

    public void SetSpeed(float speed)
    {
    }

    public float GetSampleRadius() => Mover?.SampleRadius ?? Mathf.Max(2f * _height, 1.5f);

    public bool TryValidateDestination(
        Vector3 targetPosition,
        out Vector3 sampledDestination,
        out Vector3[]? validPath,
        float maxSampleDistance = -1f)
    {
        sampledDestination = targetPosition;
        validPath = null;
        if (Owner is not Robot robot || robot.Simulation is not Simulation.Matches.Match match
            || !match.TryValidateDestination(robot.Id, targetPosition.ToNumerics(), out System.Numerics.Vector3 sampled, out System.Numerics.Vector3[]? path, maxSampleDistance))
        {
            return false;
        }

        sampledDestination = sampled.ToGodot();
        validPath = ToGodotArray(path);
        return true;
    }

    public bool TryMoveTo(Vector3 targetPosition, float stopDistance = 0.5f, float maxSampleDistance = -1f)
    {
        return Owner is Robot robot && robot.Simulation is Simulation.Matches.Match match
            && match.MoveTowards(robot.Id, targetPosition.ToNumerics(), stopDistance, maxSampleDistance);
    }

    public bool TryMoveToValidated(Vector3 sampledDestination, Vector3[]? validPath, float stopDistance = 0.5f)
    {
        return Owner is Robot robot && robot.Simulation is Simulation.Matches.Match match
            && match.MoveAlong(robot.Id, sampledDestination.ToNumerics(), ToNumericsArray(validPath), stopDistance);
    }

    public void Stop()
    {
        if (Owner is Robot robot && robot.Simulation is Simulation.Matches.Match match)
        {
            match.StopMoving(robot.Id);
        }
    }

    public bool HasReachedDestination()
    {
        RobotMover? mover = Mover;
        if (mover == null || !mover.IsMoving)
        {
            return true;
        }

        Vector3 at = Body != null && Body.IsInsideTree() ? Body.GlobalPosition : Body?.Position ?? Vector3.Zero;
        Vector3 to = mover.Destination.ToGodot();
        return new Vector2(to.X - at.X, to.Z - at.Z).Length() <= mover.StoppingDistance + 0.05f;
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
        if (new Vector2(closest.X - targetPosition.X, closest.Z - targetPosition.Z).Length() > maxSampleDistance)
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

    internal static Vector3[]? ToGodotArray(System.Numerics.Vector3[]? path)
    {
        if (path == null)
        {
            return null;
        }

        var converted = new Vector3[path.Length];
        for (int i = 0; i < path.Length; i++)
        {
            converted[i] = path[i].ToGodot();
        }

        return converted;
    }

    internal static System.Numerics.Vector3[]? ToNumericsArray(Vector3[]? path)
    {
        if (path == null)
        {
            return null;
        }

        var converted = new System.Numerics.Vector3[path.Length];
        for (int i = 0; i < path.Length; i++)
        {
            converted[i] = path[i].ToNumerics();
        }

        return converted;
    }

    private static Vector3[] ToGodot(IReadOnlyList<System.Numerics.Vector3>? points)
    {
        if (points == null)
        {
            return [];
        }

        var converted = new Vector3[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            converted[i] = points[i].ToGodot();
        }

        return converted;
    }
}
