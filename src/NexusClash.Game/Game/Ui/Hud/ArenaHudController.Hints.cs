using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Rivals;

namespace NexusClash.Ui.Hud;

/// <summary>The hints for a first match in the HUD: below the rivals panel, or left of a selection panel that reaches so high. Also what a player hears of the economy.</summary>
public sealed partial class ArenaHudController
{
    [Export] private FirstMatchHints _hints = null!;
    [Export] private EconomySounds _economySounds = null!;

    public FirstMatchHints Hints => _hints;

    private void BindHints(MatchController? match)
    {
        _hints.Bind(match);
        _economySounds.Bind(match);
    }

    private void MakeRoomForHints()
    {
        _market.SaleMade += _hints.HearSale;
        foreach (Control panel in new[] { _hints.Panel, _rivals.Panel, _selectionView.Panel })
        {
            panel.ItemRectChanged += PlaceHints;
            panel.VisibilityChanged += PlaceHints;
        }

        PlaceHints();
    }

    private void PlaceHints()
    {
        Control hint = _hints.Panel;
        Rect2 rivals = _rivals.Panel.GetGlobalRect();
        Rect2 selection = _selectionView.Panel.GetGlobalRect();
        var corner = new Vector2(_rivalsCorner.X, _rivals.Panel.Visible ? rivals.End.Y + MarketGap : _rivalsCorner.Y);
        bool isBeside = _selectionView.Panel.Visible && corner.Y + hint.GetCombinedMinimumSize().Y > selection.Position.Y;
        MoveTo(hint, isBeside ? corner with { X = selection.Position.X - MarketGap - _hudRoot.Size.X } : corner);
    }
}
