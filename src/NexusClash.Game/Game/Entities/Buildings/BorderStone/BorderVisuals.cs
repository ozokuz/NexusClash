using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.BorderStone;

/// <summary>The rune of a border stone glows for its own Team for a while after somebody crossed the line.</summary>
public sealed partial class BorderVisuals : KnowHowVisuals
{
    [Export] private Node3D _model = null!;
    [Export] private Material _dark = null!;

    public bool IsLit { get; private set; } = true;

    public override void _Ready()
    {
        base._Ready();
        Light(false);
    }

    protected override void Show(BuildingView building) => Light(building.KnowHow?.IsAlarmed == true);

    private void Light(bool isLit)
    {
        if (IsLit != isLit)
        {
            IsLit = isLit;
            WeatherVisuals.Light(_model, isLit, _dark);
        }
    }
}
