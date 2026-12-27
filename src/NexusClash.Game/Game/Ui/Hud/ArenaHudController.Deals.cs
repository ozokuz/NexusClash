using Godot;
using NexusClash.Ui.Hud.Deals;

namespace NexusClash.Ui.Hud;

/// <summary>The deals panel in the HUD: below the top strip, or the nearest place clear of the open panels and the bars.</summary>
public sealed partial class ArenaHudController
{
    [Export] private DealsPanelView _deals = null!;

    private Vector2 _dealsCorner;

    public DealsPanelView Deals => _deals;

    private void MakeRoomForDeals()
    {
        _dealsCorner = new Vector2(_deals.Panel.OffsetLeft, _deals.Panel.OffsetTop);
        _deals.Panel.MinimumSizeChanged += PlaceDeals;
        _panels.LayoutChanged += PlaceDeals;
        PlaceDeals();
    }

    private void PlaceDeals()
    {
        MoveTo(_deals.Panel, _panels.RoomFor(new Rect2(_dealsCorner, _deals.Panel.GetCombinedMinimumSize())).Position);
    }
}
