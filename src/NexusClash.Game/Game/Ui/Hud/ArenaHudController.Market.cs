using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud;

/// <summary>
/// The Market in the HUD: its list on the left, where other modes have the Idle finder, and its ticker above the Build bar.
/// In a match that has one the Idle finder stands beside the Pause button, a Spectator's panel right of the list
/// (below the match timer when it is wide) and notices above the ticker. The right of the screen is for the rivals panel.
/// </summary>
public sealed partial class ArenaHudController
{
    private const float MarketGap = 8f;
    private const int MostPlacingRounds = 4;

    [Export] private MarketPanelView _market = null!;
    [Export] private TickerView _ticker = null!;
    [Export] private Control _idleFinderRoot = null!;

    private Vector2 _idleFinderCorner;
    private Vector2 _idleFinderSpot;
    private bool _isPlacingAroundMarket;
    private bool _mustPlaceAgain;

    public MarketPanelView Market => _market;
    public TickerView Ticker => _ticker;

    private void BindMarket(MatchController? match)
    {
        _market.Bind(match);
        _ticker.Bind(match);
    }

    private void MakeRoomForMarket()
    {
        _idleFinderCorner = new Vector2(_idleFinderRoot.OffsetLeft, _idleFinderRoot.OffsetTop);
        _idleFinderSpot = _idleFinderCorner;
        foreach (Control panel in new[] { _market.Panel, _ticker.Panel, _spectatorPanel.Panel, _topLeftButtons })
        {
            panel.VisibilityChanged += PlaceAroundMarket;
            panel.Resized += PlaceAroundMarket;
        }

        PlaceAroundMarket();
    }

    /// <summary>Places everything. Moving a panel can resize it, which asks for this again halfway through; then it starts over once it is done.</summary>
    private void PlaceAroundMarket()
    {
        _mustPlaceAgain = true;
        if (_isPlacingAroundMarket)
        {
            return;
        }

        _isPlacingAroundMarket = true;
        for (int round = 0; _mustPlaceAgain && round < MostPlacingRounds; round++)
        {
            _mustPlaceAgain = false;
            PlaceOnceAroundMarket();
        }

        _isPlacingAroundMarket = false;
    }

    private void PlaceOnceAroundMarket()
    {
        Control list = _market.Panel;
        _notice.Lift = _ticker.Panel.Visible ? _ticker.Panel.Size.Y + MarketGap : 0f;
        MoveTo(_idleFinderRoot, list.Visible
            ? new Vector2(_topLeftButtons.Position.X + _topLeftButtons.GetCombinedMinimumSize().X + MarketGap, _topLeftButtons.Position.Y)
            : _idleFinderSpot);

        // The panel hangs from the middle of the screen. It moves right by what the list covers of it, and below the match timer if it reaches that.
        Control spectator = _spectatorPanel.Panel;
        float left = (_hudRoot.Size.X - spectator.Size.X) * 0.5f;
        float shift = list.Visible ? Mathf.Max(0f, list.GetGlobalRect().End.X + MarketGap - left) : 0f;
        Rect2 timer = _matchTimer.GetGlobalRect();
        bool reachesTimer = shift > 0f && left + shift + spectator.Size.X + MarketGap > timer.Position.X;
        MoveTo(spectator, new Vector2(shift, reachesTimer ? timer.End.Y + MarketGap : _topLeftButtons.Position.Y));
    }

    /// <summary>Moves what grows from its anchor to <paramref name="offset"/> from it. Setting its position would fix the size it has now.</summary>
    private static void MoveTo(Control panel, Vector2 offset)
    {
        if (panel.OffsetLeft != offset.X || panel.OffsetTop != offset.Y || panel.OffsetRight != offset.X || panel.OffsetBottom != offset.Y)
        {
            (panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) = (offset.X, offset.Y, offset.X, offset.Y);
        }
    }
}
