using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.World;

namespace NexusClash.Entities.Units;

/// <summary>
/// The movement part of a Unit view. The simulation's <see cref="UnitMover"/> owns the path and
/// moves the Unit inside the tick (ADR 0009, ADR 0012); this node reads whether it moves and
/// where to from the local viewer's match view, and draws the body between the last two ticks.
/// </summary>
public sealed partial class MoveToTarget : Node
{
    /// <summary>The Unit's radius for avoidance and collisions, in metres, without a Unit Definition.</summary>
    [Export] private float _radius = 0.25f;
    /// <summary>The Unit's height, in metres, without a Unit Definition.</summary>
    [Export] private float _height = 1.4f;
    [Export] private Node3D _body = null!;
    /// <summary>The drawn part of the Unit, offset each frame to interpolate between ticks.</summary>
    [Export] private Node3D? _visuals;

    private Transform3D _previousTransform;
    private bool _hasPreviousTransform;

    /// <summary>How many times its size the Unit is drawn, wherever it is between two ticks.</summary>
    public float DrawnSize { get; set; } = 1f;

    /// <summary>Ground height under a point, for drawing routes on the ground; null keeps a point's height.</summary>
    public Func<Vector3, float>? GroundHeight { get; set; }

    public Node3D? Body => _body;

    private Unit? OwnerUnit => _body as Unit;

    public float Radius => OwnerUnit?.Definition?.Radius ?? _radius;
    public float Height => OwnerUnit?.Definition?.Height ?? _height;

    /// <summary>True while the match view shows the Unit moving.</summary>
    public bool IsMoving => OwnerUnit?.Shown?.IsMoving ?? false;

    /// <summary>Where the Unit walks now, from its route in the match view (its own Side's only); zero when it stands.</summary>
    public Vector3 CurrentDestination => OwnerUnit?.ShownDetail?.Route?.Destination?.ToGodot() ?? Vector3.Zero;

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

    /// <summary>As <see cref="BeginTick()"/> when the body is still where an earlier tick left it: the Unit now stands at <paramref name="position"/>, facing <paramref name="yaw"/>.</summary>
    public void BeginTick(Vector3 position, float yaw)
    {
        _previousTransform = new Transform3D(new Basis(Vector3.Up, yaw), position);
        _hasPreviousTransform = true;
    }

    /// <summary>Draws the body next frame where the simulation put it, without sliding from where it was (after a restore).</summary>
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

        Transform3D current = Body.GlobalTransform;
        Transform3D standing = new(Basis.FromScale(Vector3.One * DrawnSize), Vector3.Zero);
        if (!_hasPreviousTransform || _previousTransform.IsEqualApprox(current))
        {
            // Most Units stand still, and moving a node moves all its parts.
            if (_visuals.Transform != standing)
            {
                _visuals.Transform = standing;
            }

            return;
        }

        Transform3D drawn = _previousTransform.InterpolateWith(current, Mathf.Clamp(fraction, 0f, 1f));
        _visuals.Transform = current.AffineInverse() * drawn * standing;
    }
}
