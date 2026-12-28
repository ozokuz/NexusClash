using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.Ui.Hud;

/// <summary>The Market in the HUD. Its panels stand where the panel system puts them; only its news can stand above the Build bar, once the player pinned them there.</summary>
public sealed partial class ArenaHudController
{
    private const float PanelGap = 8f;

    [Export] private MarketPanelView _market = null!;

    public MarketPanelView Market => _market;

    /// <summary>The Market's news on their own, above the Build bar.</summary>
    public TickerView Ticker => _market.LooseTicker;

    private void BindMarket(MatchController? match)
    {
        _market.Panels = _panels;
        _market.Bind(match);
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
