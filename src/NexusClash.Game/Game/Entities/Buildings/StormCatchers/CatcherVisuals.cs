using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.StormCatchers;

/// <summary>A catcher shows from afar when somebody should come and empty it.</summary>
public sealed partial class CatcherVisuals : KnowHowVisuals
{
    [Export] private Node3D _full = null!;

    /// <summary>From how full on it shows, in percent.</summary>
    [Export] private int _showsFrom = 50;

    public bool IsFull => _full.Visible;

    protected override void Show(BuildingView building) => _full.Visible = building.KnowHow?.CaughtPercent >= _showsFrom;
}
