using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Moving parts of a building that follow the Weather, a child of the building's scene. In a match without a Weather cycle, and outside a match, everything
/// stays as its scene has it.
/// </summary>
public abstract partial class WeatherVisuals : Node
{
    private MatchController? _match;
    private Building? _building;

    public override void _Ready()
    {
        _building = GetParentOrNull<Building>();
        _match = _building == null ? null : MatchController.FindFor(this);
        if (_match != null)
        {
            _match.ViewUpdated += Follow;
        }
    }

    public override void _ExitTree()
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
        }

        _match = null;
    }

    private void Follow(MatchView view)
    {
        if (_building?.Shown is not BuildingView shown)
        {
            return;
        }

        if (view.Weather is WeatherView weather)
        {
            Show(weather, shown, view);
        }
        else if (view.Shocks is ShocksView shocks)
        {
            ShowShocks(shocks);
        }
    }

    /// <summary>Shows the <paramref name="shocks"/> of the Short Economy, which has no cycle.</summary>
    protected virtual void ShowShocks(ShocksView shocks)
    {
    }

    /// <summary>Shows <paramref name="building"/> in this <paramref name="weather"/>.</summary>
    protected abstract void Show(WeatherView weather, BuildingView building, MatchView view);

    /// <summary>Darkens every lamp of <paramref name="part"/>, or lights them again.</summary>
    protected static void Light(Node part, bool isLit, Material dark)
    {
        foreach (Node lamp in part.FindChildren("Lamp", nameof(MeshInstance3D), owned: false))
        {
            ((MeshInstance3D)lamp).MaterialOverride = isLit ? null : dark;
        }
    }
}
