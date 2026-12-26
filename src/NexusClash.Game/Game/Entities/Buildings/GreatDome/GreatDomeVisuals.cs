using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Entities.Buildings.GreatDome;

/// <summary>The dome's glass is whole or broken, and its gates shut for a Storm that it keeps off. Nobody has to open them: they only say that it is Calm in there.</summary>
public sealed partial class GreatDomeVisuals : KnowHowVisuals
{
    [Export] private Node3D _glass = null!;
    [Export] private Node3D _broken = null!;
    [Export] private Node3D[] _leftLeaves = [];
    [Export] private Node3D[] _rightLeaves = [];

    /// <summary>How far an open leaf stands from where it is shut, in degrees, and how fast it gets there, in degrees a second.</summary>
    [Export] private float _openDegrees = 100f;
    [Export] private float _degreesPerSecond = 90f;

    private float _goal;
    private float _angle;

    public bool IsWhole => _glass.Visible;

    public bool AreGatesShut => _goal == 0f;

    public override void _Ready()
    {
        base._Ready();
        _goal = _angle = _openDegrees;
        Turn();
    }

    public override void _Process(double delta)
    {
        if (_angle != _goal)
        {
            _angle = Mathf.MoveToward(_angle, _goal, _degreesPerSecond * (float)delta);
            Turn();
        }
    }

    protected override void Show(BuildingView building)
    {
        if (building.KnowHow?.Roof is RoofView roof)
        {
            _glass.Visible = roof.IsWhole;
            _broken.Visible = !roof.IsWhole;
            _goal = roof is { IsWhole: true, HasPower: true } && Match?.LastView?.Weather?.Phase == WeatherPhase.Storm ? 0f : _openDegrees;
        }
    }

    private void Turn()
    {
        foreach (Node3D leaf in _leftLeaves)
        {
            leaf.RotationDegrees = new Vector3(0f, _angle, 0f);
        }

        foreach (Node3D leaf in _rightLeaves)
        {
            leaf.RotationDegrees = new Vector3(0f, -_angle, 0f);
        }
    }
}
