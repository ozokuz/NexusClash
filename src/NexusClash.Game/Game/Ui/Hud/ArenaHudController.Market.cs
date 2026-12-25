using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud;

/// <summary>
/// The Market in the HUD: its list on the left, where other modes have the Idle finder, and its ticker above the Build bar.
/// In a match that has one the Idle finder stands beside the Pause button, a Spectator's panel right of the list
/// (below the match timer when it is wide) and notices above the ticker. The right of the screen stays free.
/// </summary>
public sealed partial class ArenaHudController
{
    private const float MarketGap = 8f;

    [Export] private MarketPanelView _market = null!;
    [Export] private TickerView _ticker = null!;
    [Export] private Control _idleFinderRoot = null!;

    private Vector2 _idleFinderCorner;

    public MarketPanelView Market => _market;
    public TickerView Ticker => _ticker;

    private void BindMarket(MatchController? match)
    {
        _market.Bind(match);
        _ticker.Bind(match);
    }

    private void MakeRoomForMarket()
    {
        _idleFinderCorner = _idleFinderRoot.Position;
        foreach (Control panel in new[] { _market.Panel, _ticker.Panel, _spectatorPanel.Panel })
        {
            panel.VisibilityChanged += PlaceAroundMarket;
            panel.Resized += PlaceAroundMarket;
        }

        PlaceAroundMarket();
    }

    private void PlaceAroundMarket()
    {
        Control list = _market.Panel;
        _notice.Lift = _ticker.Panel.Visible ? _ticker.Panel.Size.Y + MarketGap : 0f;
        _idleFinderRoot.Position = list.Visible
            ? new Vector2(_topLeftButtons.Position.X + _topLeftButtons.GetCombinedMinimumSize().X + MarketGap, _topLeftButtons.Position.Y)
            : _idleFinderCorner;

        // The panel hangs from the middle of the screen. It moves right by what the list covers of it, and below the match timer if it reaches that.
        Control spectator = _spectatorPanel.Panel;
        float left = (_hudRoot.Size.X - spectator.Size.X) * 0.5f;
        float shift = list.Visible ? Mathf.Max(0f, list.GetGlobalRect().End.X + MarketGap - left) : 0f;
        Rect2 timer = _matchTimerText.GetParent().GetParent().GetParent<Control>().GetGlobalRect();
        float top = _topLeftButtons.Position.Y;
        var spot = new Vector2(left + shift, shift > 0f && left + shift + spectator.Size.X + MarketGap > timer.Position.X ? timer.End.Y + MarketGap : top);
        if (!spectator.Position.IsEqualApprox(spot))
        {
            spectator.Position = spot;
        }
    }
}
