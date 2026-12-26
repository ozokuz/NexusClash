using Godot;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Entities.Buildings.House;

/// <summary>What a home was made, authored in its scene: a storey in place of the roof, or a stove with a chimney of its own.</summary>
public sealed partial class HomeVisuals : Node
{
    [Export] private Node3D _roof = null!;
    [Export] private Node3D _chimney = null!;
    [Export] private Node3D _upperFloor = null!;
    [Export] private Node3D _stove = null!;
    [Export] private Node3D _healthBarAnchor = null!;

    /// <summary>How high the health bar floats over a home with an upper floor.</summary>
    [Export] private float _tallHealthBarHeight = 3.8f;

    private float _healthBarHeight;

    public bool Shows(UpgradeKind kind) => kind == UpgradeKind.UpperFloor ? _upperFloor.Visible : kind == UpgradeKind.Stove && _stove.Visible;

    public override void _Ready() => _healthBarHeight = _healthBarAnchor.Position.Y;

    /// <summary>Shows what was built; <see cref="UpgradeKind.None"/> until it is done.</summary>
    public void Show(UpgradeKind done)
    {
        _upperFloor.Visible = done == UpgradeKind.UpperFloor;
        _stove.Visible = done == UpgradeKind.Stove;
        _roof.Visible = !_upperFloor.Visible;
        _chimney.Visible = !_upperFloor.Visible && !_stove.Visible;
        _healthBarAnchor.Position = _healthBarAnchor.Position with { Y = _upperFloor.Visible ? _tallHealthBarHeight : _healthBarHeight };
    }
}
