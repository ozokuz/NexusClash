using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Stakes;

/// <summary>Draws what every viewer sees of the land through any fog: each stake in the ground, and a price over each building for sale.</summary>
public sealed partial class ClaimStakeViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _stakeScene = null!;
    [Export] private PackedScene _priceTagScene = null!;
    /// <summary>How high over the ground a price hangs, in metres.</summary>
    [Export] private float _priceHeight = 5f;

    private readonly Dictionary<EntityId, ClaimStake> _stakes = [];
    private readonly Dictionary<EntityId, Label3D> _prices = [];

    /// <summary>The stakes drawn now, by id.</summary>
    public IReadOnlyDictionary<EntityId, ClaimStake> Stakes => _stakes;

    /// <summary>The prices drawn now, by the building's id.</summary>
    public IReadOnlyDictionary<EntityId, Label3D> Prices => _prices;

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
        if (view.Land == null && _stakes.Count == 0 && _prices.Count == 0)
        {
            return;
        }

        DrawStakes(view.Land?.Stakes ?? []);
        DrawPrices(view.Land?.ForSale ?? []);
    }

    private void DrawStakes(IReadOnlyList<StakeView> stakes)
    {
        HashSet<EntityId> gone = [.. _stakes.Keys];
        foreach (StakeView stake in stakes)
        {
            if (gone.Remove(stake.Id))
            {
                _stakes[stake.Id].ShowView(stake);
                continue;
            }

            ClaimStake visual = _stakeScene.Instantiate<ClaimStake>();
            AddChild(visual);
            visual.Begin(stake);
            _stakes.Add(stake.Id, visual);
        }

        Free(_stakes, gone);
    }

    private void DrawPrices(IReadOnlyList<OfferView> offers)
    {
        HashSet<EntityId> gone = [.. _prices.Keys];
        foreach (OfferView offer in offers)
        {
            if (!gone.Remove(offer.Building))
            {
                Label3D made = _priceTagScene.Instantiate<Label3D>();
                AddChild(made);
                _prices.Add(offer.Building, made);
            }

            Label3D tag = _prices[offer.Building];
            tag.Position = offer.Position.ToGodot() + (Vector3.Up * _priceHeight);
            tag.Text = $"For sale: {offer.Price}";
        }

        Free(_prices, gone);
    }

    private static void Free<T>(Dictionary<EntityId, T> visuals, HashSet<EntityId> gone)
        where T : Node
    {
        foreach (EntityId id in gone)
        {
            visuals[id].QueueFree();
            visuals.Remove(id);
        }
    }
}
