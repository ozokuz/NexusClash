using System.Linq;
using NexusClash.Ui.Hud.SelectionPanel;

namespace NexusClash.Ui.Hud;

/// <summary>Keeps the placing hint up to date with the spot the placement preview is over.</summary>
public sealed partial class ArenaHudController
{
    private string _shownSpot = string.Empty;

    /// <summary>Redraws the hint when the preview moved to a spot that gives something else.</summary>
    private void RefreshPlacementSpot()
    {
        if (_placementController is { IsPlacing: true } && PlacementSpotText() != _shownSpot)
        {
            RefreshBuildMenuVisuals();
        }
    }

    /// <summary>What the building would get where the preview stands: from the Deposit under it, from its neighbours and from haulers.</summary>
    private string PlacementSpotText()
    {
        string neighbours = _placementController?.NeighbourText ?? string.Empty;
        string deposit = GoodsMatch() is { Config: { } config } match ? DepositSiteText.Of(_placementController?.SiteRecipe, match.Definitions, config.Goods) : string.Empty;
        string hauling = _placementController?.HaulingText ?? string.Empty;
        return string.Join(" · ", new[] { deposit, neighbours, hauling }.Where(part => part.Length > 0));
    }
}
