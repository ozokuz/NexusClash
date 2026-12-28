using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud;

/// <summary>The Market in the HUD. Its panels stand where the panel system puts them; only its news can stand above the Build bar, once the player pinned them there.</summary>
public sealed partial class ArenaHudController
{
    private const float PanelGap = PanelDesk.Gap;

    [Export] private MarketPanelView _market = null!;

    public MarketPanelView Market => _market;

    /// <summary>The Market's news on their own, above the Build bar.</summary>
    public TickerView Ticker => _market.LooseTicker;

    private void BindMarket(MatchController? match)
    {
        _market.Panels = _panels;
        _market.Bind(match);
    }
}
