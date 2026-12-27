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

/// <summary>What hangs below the Stockpile bar: the placement hint, and under it and the deals the alerts and notices.
/// In a match with a Market the hint stands right of its list and below the deals, and beside the open panels or below them.</summary>
public sealed partial class ArenaHudController
{
    private const float LeastHintWidth = 400f;
    private const float HintGap = 10f;

    /// <summary>How tall the mood panel is when it says everything.</summary>
    private float _wholeMoodHeight;

    private void MakeRoomForPlacementHint()
    {
        foreach (Control panel in new[] { _market.Panel, _deals.Panel, _effects.Panel, _weather.Board, _mood, _offerCard, _assemblyCard })
        {
            panel.ItemRectChanged += PlaceUnderStockpileBar;
            panel.VisibilityChanged += PlaceUnderStockpileBar;
        }

        _panels.LayoutChanged += PlaceUnderStockpileBar;
    }

    /// <summary>Puts the placement hint, the HQ alert and the notices under the Stockpile bar, however many rows it has.</summary>
    private void PlaceUnderStockpileBar()
    {
        UiPanel bar = _stockpileBar.Panel;
        // The bar tells how long the food lasts and how people feel, so a tall panel scrolls before it covers that.
        _selectionView.TopRoom = bar.Visible && bar.GetGlobalRect().End.X > _selectionView.Panel.GetGlobalRect().Position.X ? bar.GetGlobalRect().End.Y + HqAlertGap : 0f;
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
            _offerCard.OffsetTop = _offerCard.OffsetBottom = PlacementHintChip.TopOffset + belowHint;
            belowHint += _offerCard.Size.Y + HintGap;
        }

        if (_assemblyCard.Visible)
        {
            _assemblyCard.OffsetTop = _assemblyCard.OffsetBottom = PlacementHintChip.TopOffset + belowHint;
            belowHint += _assemblyCard.Size.Y + HintGap;
        }

        PlaceTrade();
        // What the deals panel and the effects show can be clicked, so nothing hangs over it.
        float belowDeals = DealsArea() is Rect2 deals ? deals.End.Y + MarketGap : 0f;
        _hqAlertPanel.OffsetTop = Mathf.Max(HqAlertTop + belowHint, belowDeals);
        _theftNotice.PlaceUnderAlert(belowHint);
        _newsNotice.PlaceUnderAlerts(belowHint, buildBar - HintGap);
        _buyoutNotice.PlaceUnderAlerts(belowHint, belowDeals);
    }

    /// <summary>Places the hint at <paramref name="top"/>, or lower where a panel leaves it no room.</summary>
    /// <returns>Where it ends.</returns>
    private float PlacePlacementHint(float top)
    {
        float left = MarketGap;
        float right = _hudRoot.Size.X - MarketGap;
        if (_market.Panel.Visible)
        {
            left = _market.Panel.GetGlobalRect().End.X + MarketGap;
            top = DealsArea() is Rect2 deals ? Mathf.Max(top, deals.End.Y + MarketGap) : top;
        }

        foreach (Rect2 panel in _panels.ShownPlaces().Where(panel => panel.Position.Y < top + PlacementHintChip.TopOffset && panel.End.Y > top))
        {
            bool isRight = panel.GetCenter().X > _hudRoot.Size.X * 0.5f;
            float newLeft = isRight ? left : Mathf.Max(left, panel.End.X + MarketGap);
            float newRight = isRight ? Mathf.Min(right, panel.Position.X - MarketGap) : right;
            if (newRight - newLeft >= LeastHintWidth)
            {
                (left, right) = (newLeft, newRight);
            }
            else
            {
                top = Mathf.Max(top, panel.End.Y + MarketGap);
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
