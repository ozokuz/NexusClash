using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>Draws what a chain of events leaves on the Map between its steps and is no building or Unit: the pegs round land that was sold, and a crown of paper before each HQ. Every viewer sees them through any fog.</summary>
public sealed partial class StoryPlaces : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _plotScene = null!;
    [Export] private PackedScene _crownScene = null!;

    /// <summary>Where the crown lies, from the middle of an HQ.</summary>
    [Export] private Vector3 _crownPlace = new(0f, 0f, 4.5f);

    private readonly Dictionary<SideId, Node3D> _plots = [];
    private readonly Dictionary<EntityId, Node3D> _crowns = [];

    /// <summary>How many sold plots are pegged out.</summary>
    public int Plots => _plots.Count;

    /// <summary>How many crowns lie there.</summary>
    public int Crowns => _crowns.Count;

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
        StoryView? story = view.Events?.Story;
        DrawPlots(story);
        if (story is { HasCrowns: true })
        {
            // A rival's as soon as somebody has seen it.
            foreach (BuildingView hq in view.Buildings.Where(building => !_crowns.ContainsKey(building.Id) && _matchController!.Config.Buildings.Find(building.Definition) is { IsHq: true }))
            {
                Lay(_crownScene, _crowns, hq.Id, hq.Position.ToGodot() + _crownPlace);
            }
        }
        else if (_crowns.Count > 0)
        {
            // Somebody went back in a Replay.
            foreach (Node3D crown in _crowns.Values)
            {
                crown.QueueFree();
            }

            _crowns.Clear();
        }
    }

    private void DrawPlots(StoryView? story)
    {
        foreach (SideId gone in _plots.Keys.Where(land => story == null || !story.Plots.Any(plot => plot.Land == land)).ToArray())
        {
            _plots[gone].QueueFree();
            _plots.Remove(gone);
        }

        foreach (StoryPlotView plot in story?.Plots ?? [])
        {
            if (!_plots.ContainsKey(plot.Land))
            {
                Lay(_plotScene, _plots, plot.Land, plot.Center.ToGodot());
            }
        }
    }

    private void Lay<T>(PackedScene scene, Dictionary<T, Node3D> laid, T key, Vector3 at)
        where T : notnull
    {
        Node3D thing = scene.Instantiate<Node3D>();
        AddChild(thing);
        thing.GlobalPosition = _matchController!.OnGround(at);
        laid.Add(key, thing);
    }
}
