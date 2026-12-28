using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;

namespace NexusClash.Ui.Hud;

/// <summary>What hangs below the Stockpile bar: the placement hint, and under it the alerts and passing news. The hint stands beside the open panels, or below them.</summary>
public sealed partial class ArenaHudController
{
    private const float LeastHintWidth = 400f;
    private const float HintGap = 10f;

    /// <summary>Puts the placement hint under the Stockpile bar, and the HQ alert and the news below that.</summary>
    private void PlaceUnderStockpileBar()
    {
        _selectionView.TopRoom = BelowNotices;
        float down = _placementController is { IsPlacing: true } ? PlacePlacementHint(PlacementHintChip.TopOffset) + HintGap - PlacementHintChip.TopOffset : 0f;
        _hqAlertPanel.OffsetTop = HqAlertTop + down;
        _theftNotice.PlaceUnderAlert(down);
        _newsNotice.PlaceUnderAlerts(down, _notices.GetGlobalRect().Grow(HintGap), _buildBar.Panel.GetGlobalRect().Position.Y - HintGap);
        _buyoutNotice.PlaceUnderAlerts(down);
    }

    /// <summary>Places the hint at <paramref name="top"/>, or lower where a panel leaves it no room.</summary>
    /// <returns>Where it ends.</returns>
    private float PlacePlacementHint(float top)
    {
        float left = PanelGap;
        float right = _hudRoot.Size.X - PanelGap;
        foreach (Rect2 panel in _panels.ShownPlaces().Append(_notices.Visible ? _notices.GetGlobalRect() : default).OrderBy(panel => panel.Position.Y).Where(panel => panel.Position.Y < top + PlacementHintChip.TopOffset && panel.End.Y > top))
        {
            bool isRight = panel.GetCenter().X > _hudRoot.Size.X * 0.5f;
            float newLeft = isRight ? left : Mathf.Max(left, panel.End.X + PanelGap);
            float newRight = isRight ? Mathf.Min(right, panel.Position.X - PanelGap) : right;
            if (newRight - newLeft >= LeastHintWidth)
            {
                (left, right) = (newLeft, newRight);
            }
            else
            {
                top = Mathf.Max(top, panel.End.Y + PanelGap);
            }
        }

        Vector2 size = _placementHint.FitTo(right - left);
        float middle = Mathf.Clamp(_hudRoot.Size.X * 0.5f, left + (size.X * 0.5f), Mathf.Max(left, right - (size.X * 0.5f)));
        UiKit.MoveTo(_placementHint.Panel, new Vector2(middle - (_hudRoot.Size.X * 0.5f), top));
        return top + size.Y;
    }

    public void RefreshBuildMenuVisuals()
    {
        MatchController? match = _boundMatch ?? MatchController.FindFor(this);
        MatchConfig? config = match?.Config;
        bool isPlacing = _placementController != null && _placementController.IsPlacing;
        DefinitionId? activeType = isPlacing && !_placementController!.IsMoving ? _placementController!.ActiveBuildingType : null;

        _buildBar?.Refresh(PlayerStockpileAmounts(), config, activeType, _playerSide?.Side ?? SideId.Cyan);

        if (_placementHint != null)
        {
            if (_placementController is { IsDrawingRoad: true, CartToolText.Length: > 0 })
            {
                _placementHint.ShowCartTool(RoadTools.ShownAs(_placementController.ActiveBuildingType, config)?.DisplayName ?? string.Empty, _placementController.CartToolText, _shownSpot = PlacementSpotText());
            }
            else if (_placementController is { IsDrawingRoad: true })
            {
                _placementHint.ShowRoad(RoadTools.ShownAs(_placementController.ActiveBuildingType, config)?.DisplayName ?? string.Empty, _placementController.MissingGoods, _shownSpot = PlacementSpotText());
            }
            else if (isPlacing)
            {
                _placementHint.Show(_placementController!.ActiveBuildingType, _placementController!.MissingGoods, config,
                    config == null || _placementController!.IsMoving ? string.Empty : match!.DescribePurchase(match.BillFor(match.LocalSide, _placementController!.ActiveBuildingType)),
                    _shownSpot = PlacementSpotText(),
                    _placementController!.SetsStake, _placementController!.FreightText, _placementController!.IsMoving);
            }
            else
            {
                _placementHint.Hide();
            }
        }

        PlaceUnderStockpileBar();
    }
}
