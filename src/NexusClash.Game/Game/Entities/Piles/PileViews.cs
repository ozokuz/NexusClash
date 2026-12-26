using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Piles;

/// <summary>Draws the Piles the local viewer's <see cref="MatchView"/> holds, which are those in sight: a node for each, made with the first view that has it and taken away with the first that doesn't.</summary>
public sealed partial class PileViews : Node3D
{
    [Export] private MatchController? _matchController;
    /// <summary>The heap of a Good without a scene of its own.</summary>
    [Export] private PackedScene _pileScene = null!;
    /// <summary>A stack of what the Good is carried in, for every Good in a Match mode where Goods lie in stores.</summary>
    [Export] private PackedScene _crateScene = null!;

    private readonly Dictionary<EntityId, Pile> _visuals = [];

    /// <summary>What is drawn now, by the Pile's id.</summary>
    public IReadOnlyDictionary<EntityId, Pile> Visuals => _visuals;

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
        HashSet<EntityId> gone = [.. _visuals.Keys];
        foreach (GroundPileView pile in view.Piles)
        {
            if (gone.Remove(pile.Id))
            {
                _visuals[pile.Id].ShowView(pile);
                continue;
            }

            GoodDefinition? good = _matchController?.Config?.Goods.Find(pile.Good);
            Pile visual = (_matchController is { GoodsLieInStores: true } ? _crateScene : good?.PileScene ?? _pileScene).Instantiate<Pile>();
            AddChild(visual);
            visual.Begin(pile, good);
            _visuals.Add(pile.Id, visual);
        }

        foreach (EntityId id in gone)
        {
            _visuals[id].QueueFree();
            _visuals.Remove(id);
        }
    }
}
