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

/// <summary>What hangs below the Stockpile bar: the placement hint, and under it and the list of effects the alerts and passing news.
/// The hint stands beside the open panels, or below them.</summary>
public sealed partial class ArenaHudController
{
    private const float LeastHintWidth = 400f;
    private const float HintGap = 10f;

    /// <summary>How tall the mood panel is when it says everything.</summary>
    private float _wholeMoodHeight;

    private bool _isPlacingUnderBar;

    private void MakeRoomForPlacementHint()
    {
        foreach (Control panel in new Control[] { _effects.Panel, _weather.Board, _mood, _offerCard, _assemblyCard })
        {
            panel.ItemRectChanged += PlaceUnderStockpileBar;
            panel.VisibilityChanged += PlaceUnderStockpileBar;
        }

        _panels.LayoutChanged += PlaceUnderStockpileBar;
    }

    /// <summary>Puts the placement hint, the HQ alert and the notices under the Stockpile bar, however many rows it has.</summary>
    private void PlaceUnderStockpileBar()
    {
        // Each edge that is moved here says that something moved.
        if (_isPlacingUnderBar)
        {
            return;
        }

        _isPlacingUnderBar = true;
        PlaceAllUnderStockpileBar();
        _isPlacingUnderBar = false;
    }

    private void PlaceAllUnderStockpileBar()
    {
        UiPanel bar = _stockpileBar.Panel;
        // The bar tells how long the food lasts and how people feel, so a tall panel scrolls before it covers that.
        float belowBar = bar.Visible && bar.GetGlobalRect().End.X > _selectionView.Panel.GetGlobalRect().Position.X ? bar.GetGlobalRect().End.Y + HqAlertGap : 0f;
        _selectionView.TopRoom = Mathf.Max(belowBar, BelowNotices);
        float down = bar.Visible ? Mathf.Max(0f, bar.OffsetTop + bar.Size.Y + HqAlertGap - HqAlertTop) : 0f;
        float top = PlacementHintChip.TopOffset + down;
        float belowHint = down;
        float buildBar = _buildBar.Panel.GetGlobalRect().Position.Y;
        if (_placementController is { IsPlacing: true })
        {
            belowHint = PlacePlacementHint(top) + HintGap - PlacementHintChip.TopOffset;
        }

        if (_weather.Board.Visible)
        {
            _weather.Board.OffsetTop = _weather.Board.OffsetBottom = PlacementHintChip.TopOffset + belowHint;
            belowHint += _weather.Board.Size.Y + HintGap;
        }

        if (_mood.Visible)
        {
            _wholeMoodHeight = _mood.HasRoom ? _mood.Size.Y : _wholeMoodHeight;
            float below = PlacementHintChip.TopOffset + belowHint + _wholeMoodHeight + HintGap + _offerCard.Size.Y + HintGap;
            _mood.HasRoom = !_offerCard.Visible || below <= buildBar;
            _mood.OffsetTop = _mood.OffsetBottom = PlacementHintChip.TopOffset + belowHint;
            belowHint += _mood.Size.Y + HintGap;
        }

        if (_offerCard.Visible)
        {
            float hangsAt = PlacementHintChip.TopOffset + belowHint;
            Vector2 size = _offerCard.GetCombinedMinimumSize();
            Rect2 place = _panels.RoomFor(new Rect2((_hudRoot.Size.X - size.X) * 0.5f, hangsAt, size));
            MoveTo(_offerCard, new Vector2(place.GetCenter().X - (_hudRoot.Size.X * 0.5f), place.Position.Y));
            // Beside an open panel it hangs over nothing.
            belowHint += Mathf.IsEqualApprox(place.Position.Y, hangsAt) ? size.Y + HintGap : 0f;
        }

        if (_assemblyCard.Visible)
        {
            _assemblyCard.OffsetTop = _assemblyCard.OffsetBottom = PlacementHintChip.TopOffset + belowHint;
            belowHint += _assemblyCard.Size.Y + HintGap;
        }

        PlaceTrade();
        // The effects can be clicked, so nothing hangs over them.
        _hqAlertPanel.OffsetTop = Mathf.Max(HqAlertTop + belowHint, BelowEffects());
        _theftNotice.PlaceUnderAlert(belowHint);
        _newsNotice.PlaceUnderAlerts(belowHint, buildBar - HintGap);
        _buyoutNotice.PlaceUnderAlerts(belowHint, BelowEffects());
    }

    /// <summary>Places the hint at <paramref name="top"/>, or lower where a panel leaves it no room.</summary>
    /// <returns>Where it ends.</returns>
    private float PlacePlacementHint(float top)
    {
        float left = PanelGap;
        float right = _hudRoot.Size.X - PanelGap;
        top = Mathf.Max(top, BelowEffects());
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
        MoveTo(_placementHint.Panel, new Vector2(middle - (_hudRoot.Size.X * 0.5f), top));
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
