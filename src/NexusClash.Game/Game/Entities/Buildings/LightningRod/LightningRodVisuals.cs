using System.Linq;
using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.LightningRod;

/// <summary>A Lightning Rod glows at its tip while one of the next strikes will come down on it.</summary>
public sealed partial class LightningRodVisuals : WeatherVisuals
{
    [Export] private Node3D _model = null!;
    [Export] private Material _darkLamp = null!;

    public bool? IsLit { get; private set; }

    protected override void Show(WeatherView weather, BuildingView building, MatchView view)
    {
        bool isLit = weather.Strikes.Any(strike => strike.Target == building.Id);
        if (isLit != IsLit)
        {
            IsLit = isLit;
            Light(_model, isLit, _darkLamp);
        }
    }
}
