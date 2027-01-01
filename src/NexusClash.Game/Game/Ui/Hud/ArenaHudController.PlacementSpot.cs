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

    /// <summary>What has to be cleared away first where the preview stands, and what the building would get there: from the Deposits in its reach or under it, from its neighbours, from haulers and from Pylons, and whether Robots there can charge and it would stand in the lee or in the warmth. For a road, how long it is and what it costs.</summary>
    private string PlacementSpotText()
    {
        if (_placementController is { IsDrawingRoad: true })
        {
            return string.Join(" · ", new[] { _placementController.RoadText, _placementController.ClearingHint, _placementController.ChargeHint }.Where(part => part.Length > 0));
        }

        string neighbours = _placementController?.NeighbourText ?? string.Empty;
        string deposit = GoodsMatch() is { Config: { } config } match ? DepositSiteText.Of(_placementController?.SiteRecipe, match.Definitions, config.Goods) : string.Empty;
        string supply = _placementController?.SupplyText ?? string.Empty;
        string hauling = _placementController?.HaulingText ?? string.Empty;
        string power = _placementController?.PowerHint ?? string.Empty;
        string charge = _placementController?.ChargeHint ?? string.Empty;
        string lee = _placementController?.LeeText ?? string.Empty;
        string air = _placementController?.AirText ?? string.Empty;
        string warmth = _placementController?.WarmthText ?? string.Empty;
        return string.Join(" · ", new[] { _placementController?.ClearingHint ?? string.Empty, supply, deposit, neighbours, hauling, power, charge, air, warmth, lee }.Where(part => part.Length > 0));
    }
}
