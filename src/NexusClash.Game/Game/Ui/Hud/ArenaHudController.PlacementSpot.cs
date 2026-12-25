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

    /// <summary>What the building would get where the preview stands: from the Deposit under it and from its neighbours.</summary>
    private string PlacementSpotText()
    {
        string neighbours = NeighbourText.Bonus(_placementController?.Neighbours?.Bonus);
        string deposit = GoodsMatch() is { Config: { } config } match ? DepositSiteText.Of(_placementController?.SiteRecipe, match.Definitions, config.Goods) : string.Empty;
        return neighbours.Length > 0 && deposit.Length > 0 ? $"{deposit} · {neighbours}" : deposit + neighbours;
    }
}
