using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Rivals;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>The hints for a first match in the HUD: below the notices and the panels that are open there, or left of a selection panel that reaches so high. Also what a player hears of the economy.</summary>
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
        foreach (Control panel in new Control[] { _hints.Panel, _selectionView.Panel, _notices })
        {
            panel.ItemRectChanged += PlaceHints;
            panel.VisibilityChanged += PlaceHints;
        }

        _panels.LayoutChanged += PlaceHints;
        _hints.Changed += () => _panels.PointAt(_hints.About);
        _hints.PanelAsked += OpenFromHint;
        // Not in the _Ready of the hints, which are a child of the panel: it takes no other child until that is over.
        UiKit.AddTooltip(_hints.Panel, _hints.Tooltip);

        PlaceHints();
    }

    private void OpenFromHint(HudPanelDefinition panel)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (panel != HudPanelTable.Research)
        {
            // That lies over all the others.
            _panels.Close(HudPanelTable.Research);
        }

        _panels.Open(panel);
    }

    private void PlaceHints()
    {
        Control hint = _hints.Panel;
        Vector2 size = hint.GetCombinedMinimumSize();
        float right = _hudRoot.Size.X + _hintCorner.X;
        Rect2 selection = _selectionView.Panel.GetGlobalRect();
        float top = Mathf.Max(_hintCorner.Y, BelowNotices);
        Rect2 place = _panels.Below(new Rect2(right - size.X, top, size));
        if (_selectionView.Panel.Visible && place.End.Y > selection.Position.Y)
        {
            right = selection.Position.X - PanelGap;
            place = _panels.Below(new Rect2(right - size.X, top, size));
        }

        UiKit.MoveTo(hint, new Vector2(right - _hudRoot.Size.X, place.Position.Y));
    }
}
