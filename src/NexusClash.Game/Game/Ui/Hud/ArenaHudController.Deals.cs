using Godot;
using NexusClash.Ui.Hud.Deals;

namespace NexusClash.Ui.Hud;

/// <summary>The deals panel in the HUD: right of the Market's list and below the top strip, or below a Spectator's panel.</summary>
public sealed partial class ArenaHudController
{
    [Export] private DealsPanelView _deals = null!;

    private Vector2 _dealsCorner;

    public DealsPanelView Deals => _deals;

    private void MakeRoomForDeals()
    {
        _dealsCorner = new Vector2(_deals.Panel.OffsetLeft, _deals.Panel.OffsetTop);
        _spectatorPanel.Panel.ItemRectChanged += PlaceDeals;
        _spectatorPanel.Panel.VisibilityChanged += PlaceDeals;
        _market.Panel.ItemRectChanged += PlaceDeals;
        PlaceDeals();
    }

    private void PlaceDeals()
    {
        Rect2 spectator = _spectatorPanel.Panel.GetGlobalRect();
        float top = _spectatorPanel.Panel.Visible ? Mathf.Max(_dealsCorner.Y, spectator.End.Y + MarketGap) : _dealsCorner.Y;
        MoveTo(_deals.Panel, new Vector2(Mathf.Max(_dealsCorner.X, _market.Panel.GetGlobalRect().End.X + MarketGap), top));
    }
}
