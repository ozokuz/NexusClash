using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Peoples;

/// <summary>A lamp that shines while the people that wanted it has its Coal, and is dark otherwise.</summary>
public sealed partial class LampVisuals : WeatherVisuals
{
    [Export] private Node3D _model = null!;
    [Export] private Light3D _light = null!;
    [Export] private Material _darkLamp = null!;

    private bool? _isLit;

    public bool IsLit => _isLit == true;

    protected override void Show(WeatherView weather, BuildingView building, MatchView view)
    {
        bool isLit = building.Conditions.HasFlag(BuildingConditionFlags.Shines);
        if (isLit == _isLit)
        {
            return;
        }

        _isLit = isLit;
        _light.Visible = isLit;
        Light(_model, isLit, _darkLamp);
    }
}
