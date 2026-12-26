using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Entities.Buildings.Shelter;

/// <summary>A Shelter shuts its door for the Storm, swings its bell while that calls people in, lights its lamp from the Omen on, and stands on brick walls once it is Bigger.</summary>
public sealed partial class ShelterVisuals : WeatherVisuals
{
    [Export] private Node3D _door = null!;
    [Export] private Node3D _bell = null!;
    [Export] private Node3D _model = null!;
    [Export] private Node3D _biggerModel = null!;
    [Export] private Material _darkLamp = null!;

    /// <summary>How far the door stands open, in degrees.</summary>
    [Export] private float _openDegrees = -115f;

    private float _openShare = 1f;
    private double _swing;
    private bool? _isLit;

    /// <summary>True once the door is shut or shutting.</summary>
    public bool IsShut { get; private set; }

    public bool IsRinging { get; private set; }

    protected override void Show(WeatherView weather, BuildingView building, MatchView view)
    {
        IsShut = weather.Phase == WeatherPhase.Storm;
        IsRinging = weather.Phase == WeatherPhase.Omen && view.SideOf(building.Side)?.Shelter is { IsBellOn: true };
        bool isBigger = building.Upgrade is { Kind: UpgradeKind.Bigger, IsClosed: false };
        (_model.Visible, _biggerModel.Visible) = (!isBigger, isBigger);
        bool isLit = weather.Phase != WeatherPhase.Calm;
        if (isLit != _isLit)
        {
            _isLit = isLit;
            Light(_model, isLit, _darkLamp);
            Light(_biggerModel, isLit, _darkLamp);
        }
    }

    public override void _Process(double delta)
    {
        _openShare = Mathf.MoveToward(_openShare, IsShut ? 0f : 1f, (float)delta * 2f);
        _door.RotationDegrees = _door.RotationDegrees with { Y = _openDegrees * _openShare };
        _swing = IsRinging ? _swing + delta : 0d;
        _bell.RotationDegrees = _bell.RotationDegrees with { Z = 28f * Mathf.Sin((float)_swing * 7f) };
    }
}
