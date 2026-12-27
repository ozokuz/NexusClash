using Godot;

namespace NexusClash.World.Glades;

/// <summary>Swings the two halves of a creature's legs against each other while it walks, as far as it gets: it stands still when the creature does.</summary>
public sealed partial class WalkingLegs : Node
{
    [Export] private Node3D _legsA = null!;
    [Export] private Node3D _legsB = null!;

    /// <summary>How far it gets with one step of each half, in metres.</summary>
    [Export] private float _stride = 3f;

    /// <summary>How far they swing to each side, in degrees.</summary>
    [Export] private float _swingDegrees = 14f;

    private Vector3 _last;
    private float _walked;
    private float _swing;

    public override void _Ready() => _last = _legsA.GlobalPosition;

    public override void _Process(double delta)
    {
        // The hips move with the creature: the legs only turn about them.
        Vector3 at = _legsA.GlobalPosition;
        float step = new Vector2(at.X - _last.X, at.Z - _last.Z).Length();
        _last = at;
        bool isWalking = step > 0.0001f && step < _stride;
        _walked = isWalking ? Mathf.PosMod(_walked + step, _stride) : _walked;
        _swing = Mathf.MoveToward(_swing, isWalking ? 1f : 0f, (float)delta * 4f);
        float angle = Mathf.DegToRad(_swingDegrees) * _swing * Mathf.Sin(_walked / _stride * Mathf.Tau);
        _legsA.Rotation = new Vector3(angle, 0f, 0f);
        _legsB.Rotation = new Vector3(-angle, 0f, 0f);
    }
}
