using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Rivals;

namespace NexusClash.Ui.Hud;

/// <summary>The hints for a first match in the HUD: below the match timer and the panels that are open there, or left of a selection panel that reaches so high. Also what a player hears of the economy.</summary>
public sealed partial class ArenaHudController
{
    [Export] private FirstMatchHints _hints = null!;
    [Export] private EconomySounds _economySounds = null!;

    private Vector2 _hintCorner;

    public FirstMatchHints Hints => _hints;

    private void BindHints(MatchController? match)
    {
        _hints.Bind(match);
        _economySounds.Bind(match);
    }

    private void MakeRoomForHints()
    {
        _hintCorner = new Vector2(_hints.Panel.OffsetLeft, _hints.Panel.OffsetTop);
        _market.SaleMade += _hints.HearSale;
        foreach (Control panel in new[] { _hints.Panel, _selectionView.Panel })
        {
            panel.ItemRectChanged += PlaceHints;
            panel.VisibilityChanged += PlaceHints;
        }

        _panels.LayoutChanged += PlaceHints;

        PlaceHints();
    }

    private void PlaceHints()
    {
        Control hint = _hints.Panel;
        Vector2 size = hint.GetCombinedMinimumSize();
        float right = _hudRoot.Size.X + _hintCorner.X;
        Rect2 selection = _selectionView.Panel.GetGlobalRect();
        Rect2 place = _panels.Below(new Rect2(right - size.X, _hintCorner.Y, size));
        if (_selectionView.Panel.Visible && place.End.Y > selection.Position.Y)
        {
            right = selection.Position.X - MarketGap;
            place = _panels.Below(new Rect2(right - size.X, _hintCorner.Y, size));
        }

        MoveTo(hint, new Vector2(right - _hudRoot.Size.X, place.Position.Y));
    }
}
