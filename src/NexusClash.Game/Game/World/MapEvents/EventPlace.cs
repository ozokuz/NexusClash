using System;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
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
    public void ShowEvent(MapEventView? mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        Shown = mapEvent;
        _sign.Visible = mapEvent != null;
        if (mapEvent != null)
        {
            _sign.Text = $"{MatchConfig.GetMapEventDisplayName(mapEvent.Event)}\n{MapEventText.Clock(mapEvent)}";
        }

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
                AddChild(_prop);
            }

            _prop?.Show(mapEvent, match);
        }
    }

    /// <summary>What a click at <paramref name="point"/> on it has Workers bring; null for nothing.</summary>
    public DefinitionId? GoodAt(Vector3 point) => _prop?.GoodAt(point);
}
