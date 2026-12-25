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
        foreach (Control panel in new[] { _deals.Panel, _market.Panel })
        {
            panel.ItemRectChanged += PlaceRivals;
            panel.VisibilityChanged += PlaceRivals;
        }

        PlaceDeals();
    }

    private void PlaceDeals()
    {
        Rect2 spectator = _spectatorPanel.Panel.GetGlobalRect();
        float top = _spectatorPanel.Panel.Visible ? Mathf.Max(_dealsCorner.Y, spectator.End.Y + MarketGap) : _dealsCorner.Y;
        MoveTo(_deals.Panel, new Vector2(Mathf.Max(_dealsCorner.X, _market.Panel.GetGlobalRect().End.X + MarketGap), top));
    }

    /// <summary>The place <paramref name="corner"/> of a panel of this <paramref name="size"/> that hangs from the right, moved below the deals panel where it would cover that.</summary>
    private Vector2 BelowDeals(Vector2 corner, Vector2 size)
    {
        Rect2 deals = _deals.Panel.GetGlobalRect();
        var place = new Rect2(_hudRoot.Size.X + corner.X - size.X, corner.Y, size);
        return _deals.Panel.Visible && place.Intersects(deals) ? corner with { Y = deals.End.Y + MarketGap } : corner;
    }
}
