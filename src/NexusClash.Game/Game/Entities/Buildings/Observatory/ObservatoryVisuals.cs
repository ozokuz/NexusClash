using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Observatory;

/// <summary>The dome of an Observatory: open, its telescope looks out and it turns after the sky; shut, there is only the shutter. Everyone sees which.</summary>
public sealed partial class ObservatoryVisuals : KnowHowVisuals
{
    [Export] private Node3D _dome = null!;
    [Export] private Node3D _telescope = null!;
    [Export] private Node3D _shutter = null!;

    /// <summary>How fast the open dome turns, in degrees a second.</summary>
    [Export] private float _turnSpeed = 3f;

    public bool IsOpen => _telescope.Visible;

    public override void _Process(double delta)
    {
        if (Match != null && IsOpen)
        {
            _dome.RotateY(Mathf.DegToRad(_turnSpeed) * (float)delta);
        }
    }

    protected override void Show(BuildingView building)
    {
        bool isOpen = building.Learning?.IsDomeOpen == true;
        (_telescope.Visible, _shutter.Visible) = (isOpen, !isOpen);
    }
}
