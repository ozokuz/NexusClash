using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Entities.Buildings.FieldCamp;

/// <summary>A camp puts its fire out and ties its flaps shut for a Storm.</summary>
public sealed partial class CampVisuals : WeatherVisuals
{
    [Export] private Node3D _fire = null!;
    [Export] private Node3D _flaps = null!;

    public bool IsShut => _flaps.Visible;

    protected override void Show(WeatherView weather, BuildingView building, MatchView view)
    {
        _flaps.Visible = weather.Phase == WeatherPhase.Storm;
        _fire.Visible = !_flaps.Visible;
    }
}
