using Godot;
using NexusClash.Ui.Hud.Rivals;

namespace NexusClash.Ui.Hud;

/// <summary>The rivals panel in the HUD: at the right edge below the match timer, or below a Spectator's panel
/// where that reaches so far. While it is open beside a high selection panel, it stands left of that one.</summary>
public sealed partial class ArenaHudController
{
    [Export] private RivalsPanelView _rivals = null!;

    private Vector2 _rivalsCorner;
    private bool _isPlacingRivals;

    public RivalsPanelView Rivals => _rivals;

    private void MakeRoomForRivals()
    {
        _rivalsCorner = new Vector2(_rivals.Panel.OffsetLeft, _rivals.Panel.OffsetTop);
        foreach (Control panel in new[] { _rivals.Panel, _spectatorPanel.Panel, _selectionView.Panel })
        {
            panel.ItemRectChanged += PlaceRivals;
            panel.VisibilityChanged += PlaceRivals;
        }

        PlaceRivals();
    }

    private void PlaceRivals()
    {
        // Moving the panel asks for this again.
        if (_isPlacingRivals)
        {
            return;
        }

        _isPlacingRivals = true;
        Control rivals = _rivals.Panel;
        Vector2 size = rivals.GetCombinedMinimumSize();
        Vector2 corner = _rivalsCorner;
        Rect2 spectator = _spectatorPanel.Panel.GetGlobalRect();
        if (_spectatorPanel.Panel.Visible && spectator.End.X + MarketGap > _hudRoot.Size.X + corner.X - size.X)
        {
            corner.Y = Mathf.Max(corner.Y, spectator.End.Y + MarketGap);
        }

        Rect2 selection = _selectionView.Panel.GetGlobalRect();
        if (_selectionView.Panel.Visible && corner.Y + size.Y > selection.Position.Y)
        {
            corner.X = selection.Position.X - MarketGap - _hudRoot.Size.X;
        }

        MoveTo(rivals, BelowDeals(corner, size));
        _isPlacingRivals = false;
    }
}
