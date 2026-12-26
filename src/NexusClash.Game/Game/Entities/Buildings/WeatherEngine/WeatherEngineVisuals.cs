using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Entities.Buildings.WeatherEngine;

/// <summary>The fan turns while the machine has power. A pulled lever stays down until that Storm is over, and as long a cloud hangs over the horn, for everybody who sees the machine.</summary>
public sealed partial class WeatherEngineVisuals : KnowHowVisuals
{
    [Export] private Node3D _fan = null!;
    [Export] private Node3D _cloud = null!;
    [Export] private Node3D _now = null!;
    [Export] private Node3D _back = null!;
    [Export] private Node3D _worse = null!;

    /// <summary>How far a pulled lever leans, in degrees.</summary>
    [Export] private float _pulledDegrees = 45f;

    /// <summary>How fast the fan turns, in turns a second, and how fast it gets there.</summary>
    [Export] private float _turnsPerSecond = 0.5f;
    [Export] private float _pulledTurnsPerSecond = 1.5f;
    [Export] private float _changePerSecond = 0.5f;

    private float _goal;
    private float _speed;

    public bool HasCloud => _cloud.Visible;

    public bool IsDown(WeatherLever lever) => LeverOf(lever).RotationDegrees.X > 0f;

    public override void _Process(double delta)
    {
        _speed = Mathf.MoveToward(_speed, _goal, _changePerSecond * (float)delta);
        if (_speed > 0f)
        {
            _fan.RotateY(_speed * Mathf.Tau * (float)delta);
        }
    }

    protected override void Show(BuildingView building)
    {
        if (building.KnowHow?.Engine is not EngineView engine)
        {
            return;
        }

        _goal = !engine.HasPower ? 0f : engine.Pulled != null ? _pulledTurnsPerSecond : _turnsPerSecond;
        _cloud.Visible = engine.Pulled != null;
        foreach (Node3D lever in new[] { _now, _back, _worse })
        {
            bool isDown = engine.Pulled is WeatherLever pulled && LeverOf(pulled) == lever;
            lever.RotationDegrees = new Vector3(isDown ? _pulledDegrees : 0f, 0f, 0f);
        }
    }

    private Node3D LeverOf(WeatherLever lever) => lever switch
    {
        WeatherLever.Now => _now,
        WeatherLever.Back => _back,
        _ => _worse,
    };
}
