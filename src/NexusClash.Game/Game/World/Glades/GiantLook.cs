using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>A giant that is up. It faces where it walks, with a line on the ground as far as it will go.</summary>
public sealed partial class GiantLook : Node3D
{
    /// <summary>How fast it catches up with where the match has it, per second.</summary>
    private const float Smoothing = 10f;

    /// <summary>A line of 1 m along the giant's own forward.</summary>
    [Export] private Node3D _line = null!;

    private Vector3 _target;
    private bool _isPlaced;

    public void Show(GiantView giant)
    {
        _target = giant.Position.ToGodot();
        Vector3 way = giant.End.ToGodot() - _target;
        if (!_isPlaced)
        {
            _isPlaced = true;
            GlobalPosition = _target;
            GlobalRotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
        }

        _line.Scale = new Vector3(1f, 1f, Mathf.Max(0.1f, way.Length()));
    }

    public override void _Process(double delta) => GlobalPosition = GlobalPosition.Lerp(_target, 1f - Mathf.Exp(-Smoothing * (float)delta));
}
