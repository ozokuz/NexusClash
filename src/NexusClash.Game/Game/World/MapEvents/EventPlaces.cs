using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>Draws the places of the Map events, which every viewer sees through any fog.</summary>
public sealed partial class EventPlaces : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _placeScene = null!;
    [Export] private PackedScene _rampScene = null!;

    [Export] private PackedScene _ringScene = null!;

    private readonly List<EventPlace> _places = [];
    private readonly Dictionary<System.Numerics.Vector3, StoneRing> _rings = [];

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
                EventPlace place = (i == events.Ramp?.Ground ? _rampScene : _placeScene).Instantiate<EventPlace>();
                AddChild(place);
                place.Begin(events.Grounds[i], _matchController!);
                _places.Add(place);

                // Where a people lives stands its settlement, and no event comes there.
                if (view.Peoples.Any(people => people.Ground == i))
                {
                    place.Visible = false;
                    place.ProcessMode = ProcessModeEnum.Disabled;
                }
            }

            int number = events.Current?.NumberOf(i) ?? -1;
            MapEventView? here = number >= 0 ? events.Current : events.LeftOpen?.NumberOf(i) >= 0 ? events.LeftOpen : null;
            if (_places[i] is RampPlace ramp && events.Ramp != null)
            {
                ramp.ShowRamp(events.Ramp, here, _matchController!);
            }
            else
            {
                _places[i].ShowEvent(here, number, _matchController!);
            }
        }

        DrawRings(events.Open?.Rings ?? []);
    }

    /// <summary>White stones stay a while after their event, so they belong to no place.</summary>
    private void DrawRings(ValueList<RingView> rings)
    {
        foreach (System.Numerics.Vector3 gone in _rings.Keys.Where(center => !rings.Any(ring => ring.Center == center)).ToArray())
        {
            _rings[gone].QueueFree();
            _rings.Remove(gone);
        }

        foreach (RingView ring in rings.Where(ring => !ring.IsArena))
        {
            if (!_rings.TryGetValue(ring.Center, out StoneRing? stones))
            {
                stones = _ringScene.Instantiate<StoneRing>();
                AddChild(stones);
                _rings.Add(ring.Center, stones);
            }

            stones.Show(ring, _matchController!);
        }
    }
}
