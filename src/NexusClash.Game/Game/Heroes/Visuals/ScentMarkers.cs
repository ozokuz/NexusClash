using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>
/// Marks in the world where the Heroes of the local viewer's Side smell that an enemy was brought the most Goods: the icon of the Good
/// over its name in that Side's colour, through the Fog of war. A Spectator sees what every Hero smells.
/// </summary>
public sealed partial class ScentMarkers : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _markerScene = null!;

    private readonly List<ScentMarker> _markers = [];

    /// <summary>What is marked now.</summary>
    public IReadOnlyList<ScentMarker> Markers => _markers;

    /// <summary>Everything the Heroes in <paramref name="view"/> smell that its viewer knows of.</summary>
    public static IEnumerable<ScentView> ScentsIn(MatchView view)
    {
        foreach (UnitView unit in view.Units)
        {
            foreach (ScentView scent in unit.Detail?.Hero?.Scents ?? [])
            {
                yield return scent;
            }
        }
    }

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        int count = 0;
        foreach (ScentView scent in ScentsIn(view))
        {
            if (count == _markers.Count)
            {
                ScentMarker made = _markerScene.Instantiate<ScentMarker>();
                AddChild(made);
                _markers.Add(made);
            }

            _markers[count].Show(scent);
            count++;
        }

        for (int i = _markers.Count - 1; i >= count; i--)
        {
            _markers[i].QueueFree();
            _markers.RemoveAt(i);
        }
    }
}
