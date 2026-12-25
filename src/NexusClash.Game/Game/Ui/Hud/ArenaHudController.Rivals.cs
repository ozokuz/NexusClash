using Godot;
using NexusClash.Ui.Hud.Rivals;

namespace NexusClash.Ui.Hud;

/// <summary>The rivals panel in the HUD: at the right edge below the match timer, or below a Spectator's panel where that reaches so far.</summary>
public sealed partial class ArenaHudController
{
    [Export] private RivalsPanelView _rivals = null!;

    private float _rivalsTop;

    public RivalsPanelView Rivals => _rivals;

    private void MakeRoomForRivals()
    {
        _rivalsTop = _rivals.Panel.OffsetTop;
        foreach (Control panel in new[] { _rivals.Panel, _spectatorPanel.Panel })
        {
            panel.ItemRectChanged += PlaceRivals;
            panel.VisibilityChanged += PlaceRivals;
        }

        PlaceRivals();
    }

    private void PlaceRivals()
    {
        Control rivals = _rivals.Panel;
        Rect2 spectator = _spectatorPanel.Panel.GetGlobalRect();
        bool isInTheWay = _spectatorPanel.Panel.Visible && spectator.End.X + MarketGap > rivals.GetGlobalRect().Position.X;
        MoveTo(rivals, new Vector2(rivals.OffsetLeft, isInTheWay ? Mathf.Max(_rivalsTop, spectator.End.Y + MarketGap) : _rivalsTop));
    }
}
