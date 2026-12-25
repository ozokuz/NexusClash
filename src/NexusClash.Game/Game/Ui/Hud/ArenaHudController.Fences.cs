using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;

namespace NexusClash.Ui.Hud;

/// <summary>Tells the player when a neighbour offers a trade over the fence, since nobody looks at every fence all the time.</summary>
public sealed partial class ArenaHudController
{
    private ValueList<FenceView> _knownFences = [];
    private MatchController? _fenceMatch;

    private void BindFences(MatchController? match)
    {
        if (_fenceMatch != null)
        {
            _fenceMatch.ViewUpdated -= NoteFenceOffers;
        }

        _fenceMatch = match;
        _knownFences = [];
        if (match != null)
        {
            match.ViewUpdated += NoteFenceOffers;
        }
    }

    private void NoteFenceOffers(MatchView view)
    {
        if (view.Fences == _knownFences)
        {
            return;
        }

        foreach (FenceView offer in view.Fences.Where(fence => fence.State == FenceState.Offered && !_knownFences.Contains(fence)))
        {
            if (_fenceMatch?.ControlledSide is SideId side && offer.OfferedBy != side
                && view.TryGetBuilding(offer.Maker, out BuildingView maker) && view.TryGetBuilding(offer.User, out BuildingView user))
            {
                BuildingView own = maker.Side == side ? maker : user;
                string trade = NeighbourhoodText.Trade(offer, maker.Side == side, offer.OfferedBy, view.Market, _fenceMatch.Config.Goods);
                ShowNotice($"Over the fence at your {MatchConfig.DisplayNameOf(own.Definition, _fenceMatch.Config)}: {trade}?");
            }
        }

        _knownFences = view.Fences;
    }
}
