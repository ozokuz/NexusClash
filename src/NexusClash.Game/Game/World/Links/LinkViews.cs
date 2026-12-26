using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Links;

/// <summary>Draws the balloons and the open trenches the local viewer's <see cref="MatchView"/> holds. A hoist moves its own parts (<see cref="Entities.Buildings.CliffHoist.HoistVisuals"/>).</summary>
public sealed partial class LinkViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _balloonScene = null!;
    [Export] private PackedScene _trenchScene = null!;

    private readonly Dictionary<EntityId, BalloonVisual> _balloons = [];
    private readonly Dictionary<EntityId, TrenchVisual> _trenches = [];
    private readonly HashSet<EntityId> _gone = [];
    private long _shownTick;

    /// <summary>The balloons that are drawn now, on their Masts and in the air, by the id of their link.</summary>
    public IReadOnlyDictionary<EntityId, BalloonVisual> Balloons => _balloons;

    /// <summary>The trenches that lie open now.</summary>
    public IReadOnlyDictionary<EntityId, TrenchVisual> Trenches => _trenches;

    public static LinkViews? FindFor(MatchController? match) => match?.GetNodeOrNull<LinkViews>("%Links");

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
        if (_matchController is not MatchController match || (view.Links.Count == 0 && _balloons.Count == 0 && _trenches.Count == 0))
        {
            return;
        }

        float seconds = (view.Tick - _shownTick) * TickRate.TickSeconds;
        _shownTick = view.Tick;
        _gone.Clear();
        _gone.UnionWith(_balloons.Keys);
        _gone.UnionWith(_trenches.Keys);
        foreach (LinkView link in view.Links)
        {
            if (link.Kind == LinkKind.Balloon)
            {
                if (!_gone.Remove(link.Id))
                {
                    BalloonVisual made = _balloonScene.Instantiate<BalloonVisual>();
                    AddChild(made);
                    _balloons.Add(link.Id, made);
                }

                _balloons[link.Id].ShowView(link, match.Config.Goods, seconds);
            }
            else if (link is { Kind: LinkKind.Pipe, Trouble: LinkTrouble.BeingDug })
            {
                if (!_gone.Remove(link.Id))
                {
                    TrenchVisual dug = _trenchScene.Instantiate<TrenchVisual>();
                    AddChild(dug);
                    _trenches.Add(link.Id, dug);
                }

                _trenches[link.Id].Lay(link, match);
            }
        }

        foreach (EntityId id in _gone)
        {
            if (_balloons.Remove(id, out BalloonVisual? balloon))
            {
                balloon.QueueFree();
            }

            if (_trenches.Remove(id, out TrenchVisual? trench))
            {
                trench.QueueFree();
            }
        }
    }
}
