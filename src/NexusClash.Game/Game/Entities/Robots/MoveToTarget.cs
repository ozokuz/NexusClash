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
/// moves the Robot inside the tick (ADR 0009, ADR 0012); this node reads whether it moves and
/// where to from the local viewer's match view, and draws the body between the last two ticks.
/// </summary>
public sealed partial class MoveToTarget : Node
{
    /// <summary>The Robot's radius for avoidance and collisions, in metres, without a Robot Definition.</summary>
    [Export] private float _radius = 0.45f;
    /// <summary>The Robot's height, in metres, without a Robot Definition.</summary>
    [Export] private float _height = 1.4f;
    [Export] private Node3D _body = null!;
    /// <summary>The drawn part of the Robot, offset each frame to interpolate between ticks.</summary>
    [Export] private Node3D? _visuals;

    private Transform3D _previousTransform;
    private bool _hasPreviousTransform;

    /// <summary>Ground height under a point, for drawing routes on the ground; null keeps a point's height.</summary>
    public Func<Vector3, float>? GroundHeight { get; set; }

    public Node3D? Body => _body;

    private Robot? OwnerRobot => _body as Robot;

    public float Radius => OwnerRobot?.Definition?.Radius ?? _radius;
    public float Height => OwnerRobot?.Definition?.Height ?? _height;

    /// <summary>True while the match view shows the Robot moving.</summary>
    public bool IsMoving => OwnerRobot?.Shown?.IsMoving ?? false;

    /// <summary>Where the Robot walks now, from its route in the match view (its own Side's only); zero when it stands.</summary>
    public Vector3 CurrentDestination => OwnerRobot?.ShownDetail?.Route?.Destination?.ToGodot() ?? Vector3.Zero;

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
}
