using System;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.MapEvents;

namespace NexusClash.World.MapEvents;

/// <summary>One of the old paved places of a Map, authored in event_place.tscn. A Map event that comes here is named above it, and from its Call on its <see cref="MapEventProp"/> stands on it.</summary>
public sealed partial class EventPlace : Node3D
{
    [Export] private Label3D _sign = null!;

    private EntityId _shownEvent;
    private MapEventProp? _prop;

    /// <summary>The event the viewer knows to be coming here or open here; null for none.</summary>
    public MapEventView? Shown { get; private set; }

    public MapEventProp? Prop => _prop;

    public string SignText => _sign.Visible ? _sign.Text : string.Empty;

    public void Begin(EventGroundView ground)
    {
        Position = ground.Position.ToGodot();
        _sign.Visible = false;
    }

    /// <summary>Shows <paramref name="mapEvent"/>; null when none is here.</summary>
    /// <param name="number">Which of its places this is, from 0.</param>
    public void ShowEvent(MapEventView? mapEvent, int number, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        Shown = mapEvent;
        _sign.Visible = mapEvent != null;
        if (_prop != null && (mapEvent is not { IsOpen: true } || mapEvent.Id != _shownEvent))
        {
            _prop.Leave();
            _prop = null;
        }

        if (mapEvent is { IsOpen: true })
        {
            if (_prop == null && MatchConfig.FindMapEvent(mapEvent.Event)?.Prop is PackedScene scene)
            {
                _shownEvent = mapEvent.Id;
                _prop = scene.Instantiate<MapEventProp>();
                _prop.Number = number;
                AddChild(_prop);
            }

            _prop?.Show(mapEvent, match);
        }

        if (mapEvent != null)
        {
            string name = MatchConfig.GetMapEventDisplayName(mapEvent.Event);
            string note = _prop?.Note ?? string.Empty;
            _sign.Text = $"{(MatchConfig.FindMapEvent(mapEvent.Event) is { IsRoute: true } ? $"{name} {number + 1}" : name)}\n{(note.Length > 0 ? $"{note}\n" : string.Empty)}{MapEventText.Clock(mapEvent)}";
        }
    }

    /// <summary>What a click at <paramref name="point"/> on it has Workers do; null for nothing.</summary>
    public EventWork? WorkAt(Vector3 point) => _prop?.WorkAt(point);
}
