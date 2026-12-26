using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Entities.Buildings.WeatherVane;

/// <summary>
/// A Weather Vane lights the lamp of the phase its viewer knows of, turns its cups faster the worse it gets, and its arrow points where the wind comes from. In the Short Economy the lamps
/// tell of shocks: green for none, amber while one is forecast, red while one is on.
/// </summary>
public sealed partial class WeatherVaneVisuals : WeatherVisuals
{
    [Export] private Node3D _calm = null!;
    [Export] private Node3D _omen = null!;
    [Export] private Node3D _storm = null!;
    [Export] private Node3D _arrow = null!;
    [Export] private Node3D _cups = null!;
    [Export] private Material _darkLamp = null!;

    private WeatherPhase? _phase;
    private float? _wind;
    private float _yaw;

    /// <summary>Whose lamp is lit; null while all three are, outside a match.</summary>
    public WeatherPhase? Phase => _phase;

    protected override void Show(WeatherView weather, BuildingView building, MatchView view)
    {
        _yaw = building.Yaw;
        _wind = weather.WindYaw;
        LightLamp(weather.Phase);
    }

    protected override void ShowShocks(ShocksView shocks) =>
        LightLamp(shocks.Current != null ? WeatherPhase.Storm : shocks.Forecast != null ? WeatherPhase.Omen : WeatherPhase.Calm);

    private void LightLamp(WeatherPhase phase)
    {
        if (phase == _phase)
        {
            return;
        }

        _phase = phase;
        Light(_calm, _phase == WeatherPhase.Calm, _darkLamp);
        Light(_omen, _phase == WeatherPhase.Omen, _darkLamp);
        Light(_storm, _phase == WeatherPhase.Storm, _darkLamp);
    }

    public override void _Process(double delta)
    {
        if (_phase == null)
        {
            return;
        }

        float speed = _phase switch { WeatherPhase.Storm => 14f, WeatherPhase.Omen => 7f, _ => 1.5f };
        _cups.RotateY(speed * (float)delta);

        // Until the wind of the Storm is known the arrow drifts about.
        float goal = _wind is float wind ? wind + Mathf.Pi - _yaw : _arrow.Rotation.Y + (0.4f * (float)delta);
        _arrow.Rotation = _arrow.Rotation with { Y = Mathf.LerpAngle(_arrow.Rotation.Y, goal, Mathf.Min(1f, (float)delta * 2f)) };
    }
}
