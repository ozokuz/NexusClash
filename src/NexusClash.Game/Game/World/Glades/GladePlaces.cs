using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>Draws the Glades of the Map as the viewer knows them: where they are is no secret. Guests from them sit at the HQ they came to.</summary>
public sealed partial class GladePlaces : Node3D
{
    /// <summary>How high something rides on whoever carries it, in metres.</summary>
    private const float CarryHeight = 0.9f;

    [Export] private MatchController? _matchController;
    [Export] private PackedScene _placeScene = null!;

    /// <summary>Where a guest sits, from the middle of its HQ.</summary>
    [Export] private Vector3 _guestSeat = new(2.2f, 0f, 3.6f);

    private readonly Dictionary<EntityId, GladePlace> _places = [];
    private readonly List<Node3D> _guests = [];
    private readonly Dictionary<EntityId, Node3D> _burdens = [];
    private ValueList<GladeGuestView> _shownGuests = [];

    /// <summary>The circle in which time stands still, 1 m in radius.</summary>
    [Export] private PackedScene _stoppedTimeScene = null!;

    private readonly List<Node3D> _stoppedTimes = [];

    /// <summary>A star that drifts, and the fire where a lantern broke.</summary>
    [Export] private PackedScene _starScene = null!;
    [Export] private PackedScene _fireScene = null!;

    private readonly List<(StarKind Kind, Node3D Node)> _stars = [];

    /// <summary>The light on the ground between two lamps, 1 m long.</summary>
    [Export] private PackedScene _litWayScene = null!;

    private readonly List<Node3D> _litWays = [];
    private ValueList<LitWayView> _shownWays = [];

    /// <summary>A giant that is up, and the line it walks along.</summary>
    [Export] private PackedScene _giantScene = null!;

    private readonly List<GiantLook> _giants = [];

    public IReadOnlyDictionary<EntityId, GladePlace> Places => _places;

    /// <summary>What was taken out of a Glade, where it lies or in the arms of whoever carries it.</summary>
    public IReadOnlyDictionary<EntityId, Node3D> Burdens => _burdens;

    /// <summary>Who sits at an HQ now.</summary>
    public IReadOnlyList<Node3D> Guests => _guests;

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
        if (view.Glades is not GladesView glades)
        {
            return;
        }

        foreach (GladeView glade in glades.All)
        {
            if (!_places.TryGetValue(glade.Id, out GladePlace? place))
            {
                place = _placeScene.Instantiate<GladePlace>();
                AddChild(place);
                place.Begin(glade, _matchController!);
                _places.Add(glade.Id, place);
            }

            place.Show(glade, _matchController!);
        }

        if (glades.Burdens.Count > 0 || _burdens.Count > 0)
        {
            ShowBurdens(glades);
        }

        if (glades.StoppedTimes.Count > 0 || _stoppedTimes.Count > 0)
        {
            ShowStoppedTimes(glades.StoppedTimes);
        }

        if (glades.Stars.Count > 0 || _stars.Count > 0)
        {
            ShowStars([.. glades.Stars.Where(star => star.Kind is StarKind.Adrift or StarKind.Fire)]);
        }

        if (!glades.LitWays.Equals(_shownWays))
        {
            ShowLitWays(glades.LitWays);
        }

        GiantView[] giants = [.. glades.Giants.Where(giant => giant.Seconds != null)];
        while (_giants.Count > giants.Length)
        {
            _giants[^1].QueueFree();
            _giants.RemoveAt(_giants.Count - 1);
        }

        for (int i = 0; i < giants.Length; i++)
        {
            if (i == _giants.Count)
            {
                _giants.Add(_giantScene.Instantiate<GiantLook>());
                AddChild(_giants[i]);
            }

            _giants[i].Show(giants[i]);
        }

        if (!glades.Guests.Equals(_shownGuests))
        {
            ShowGuests(glades.Guests);
        }
    }

    private void ShowBurdens(GladesView glades)
    {
        foreach (EntityId gone in _burdens.Keys.Where(id => glades.Burdens.All(burden => burden.Id != id)).ToArray())
        {
            _burdens[gone].QueueFree();
            _burdens.Remove(gone);
        }

        foreach (GladeBurdenView burden in glades.Burdens)
        {
            if (!_burdens.TryGetValue(burden.Id, out Node3D? node) && _matchController!.Config.FindBurden(burden.Kind)?.Scene is PackedScene look)
            {
                node = look.Instantiate<Node3D>();
                AddChild(node);
                _burdens.Add(burden.Id, node);
            }

            if (node != null)
            {
                Vector3 at = _matchController!.TryGetUnit(burden.Carrier, out Unit? carrier) ? carrier.GlobalPosition + (Vector3.Up * CarryHeight) : burden.Position.ToGodot();
                node.GlobalPosition = at;
            }
        }
    }

    private void ShowStoppedTimes(ValueList<StoppedTimeView> stopped)
    {
        while (_stoppedTimes.Count > stopped.Count)
        {
            _stoppedTimes[^1].QueueFree();
            _stoppedTimes.RemoveAt(_stoppedTimes.Count - 1);
        }

        for (int i = 0; i < stopped.Count; i++)
        {
            if (i == _stoppedTimes.Count)
            {
                _stoppedTimes.Add(_stoppedTimeScene.Instantiate<Node3D>());
                AddChild(_stoppedTimes[i]);
            }

            _stoppedTimes[i].GlobalPosition = stopped[i].Position.ToGodot();
            _stoppedTimes[i].Scale = new Vector3(stopped[i].Radius, 1f, stopped[i].Radius);
        }
    }

    private void ShowStars(StarView[] stars)
    {
        for (int i = 0; i < stars.Length; i++)
        {
            if (i < _stars.Count && _stars[i].Kind != stars[i].Kind)
            {
                _stars[i].Node.QueueFree();
                _stars.RemoveAt(i);
            }

            if (i >= _stars.Count || _stars[i].Kind != stars[i].Kind)
            {
                Node3D star = (stars[i].Kind == StarKind.Adrift ? _starScene : _fireScene).Instantiate<Node3D>();
                AddChild(star);
                _stars.Insert(i, (stars[i].Kind, star));
            }

            _stars[i].Node.GlobalPosition = stars[i].Position.ToGodot();
        }

        while (_stars.Count > stars.Length)
        {
            _stars[^1].Node.QueueFree();
            _stars.RemoveAt(_stars.Count - 1);
        }
    }

    private void ShowLitWays(ValueList<LitWayView> ways)
    {
        _litWays.ForEach(way => way.QueueFree());
        _litWays.Clear();
        _shownWays = ways;
        foreach (LitWayView way in ways)
        {
            Vector3 from = way.From.ToGodot();
            Vector3 along = way.To.ToGodot() - from;
            Node3D light = _litWayScene.Instantiate<Node3D>();
            AddChild(light);
            light.GlobalPosition = from;
            light.Rotation = new Vector3(0f, Mathf.Atan2(along.X, along.Z), 0f);
            light.Scale = new Vector3(1f, 1f, along.Length());
            _litWays.Add(light);
        }
    }

    private void ShowGuests(ValueList<GladeGuestView> guests)
    {
        _guests.ForEach(guest => guest.QueueFree());
        _guests.Clear();
        _shownGuests = guests;
        foreach (GladeGuestView guest in guests)
        {
            if (_matchController!.Config.FindGuest(guest.Guest)?.Look is PackedScene look && _matchController.GetHq(guest.Side) is Node3D hq)
            {
                Node3D sitting = look.Instantiate<Node3D>();
                AddChild(sitting);
                sitting.GlobalPosition = hq.GlobalPosition + _guestSeat;
                _guests.Add(sitting);
            }
        }
    }
}
