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
            if (_fenceMatch is MatchController match && !match.Controls(offer.OfferedBy)
                && view.TryGetBuilding(offer.Maker, out BuildingView maker) && view.TryGetBuilding(offer.User, out BuildingView user))
            {
                bool sells = match.Controls(maker.Side);
                BuildingView own = sells ? maker : user;
                string trade = NeighbourhoodText.Trade(offer, sells, offer.OfferedBy, view.Market, match.Config.Goods);
                ShowNotice($"Over the fence at your {MatchConfig.DisplayNameOf(own.Definition, match.Config)}: {trade}?");
            }
        }

        _knownFences = view.Fences;
    }
}
