using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Deals;

namespace NexusClash.World.Traders;

/// <summary>Draws the landings of the Traders, which every viewer sees through any fog.</summary>
public sealed partial class TraderLandings : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _landingScene = null!;

    private readonly List<TraderLanding> _landings = [];

    /// <summary>The landings drawn, in the Market's order.</summary>
    public IReadOnlyList<TraderLanding> Landings => _landings;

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
        if (view.Market is not MarketView market)
        {
            return;
        }

        for (int i = 0; i < market.Landings.Count; i++)
        {
            if (i == _landings.Count)
            {
                TraderLanding landing = _landingScene.Instantiate<TraderLanding>();
                AddChild(landing);
                landing.Begin(market.Landings[i]);
                _landings.Add(landing);
            }

            TraderVisit? visit = market.Trader?.Landing == i ? market.Trader : null;
            _landings[i].ShowVisit(visit, view.Tick, visit == null ? string.Empty : SignOf(visit, market));
        }
    }

    private string SignOf(TraderVisit visit, MarketView market)
    {
        string offer = DealsText.Offer(visit, _matchController!.Config.Goods);
        return market.SentToTrader.Count == 0 ? offer : $"{offer}\n{DealsText.Sent(market.SentToTrader)}";
    }
}
