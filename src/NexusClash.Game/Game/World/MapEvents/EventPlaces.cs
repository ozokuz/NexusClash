using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>Draws the places of the Map events, which every viewer sees through any fog.</summary>
public sealed partial class EventPlaces : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _placeScene = null!;

    private readonly List<EventPlace> _places = [];

    /// <summary>The places drawn, numbered as <see cref="MapEventsView.Grounds"/>.</summary>
    public IReadOnlyList<EventPlace> Places => _places;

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
        if (view.Events is not MapEventsView events)
        {
            return;
        }

        for (int i = 0; i < events.Grounds.Count; i++)
        {
            if (i == _places.Count)
            {
                EventPlace place = _placeScene.Instantiate<EventPlace>();
                AddChild(place);
                place.Begin(events.Grounds[i]);
                _places.Add(place);
            }

            int number = events.Current?.NumberOf(i) ?? -1;
            _places[i].ShowEvent(number >= 0 ? events.Current : null, number, _matchController!);
        }
    }
}
