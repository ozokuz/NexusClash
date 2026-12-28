using System.Collections.Generic;
using System.Linq;
using NexusClash.Player;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// The table of all panels of the HUD, in the order of their buttons. The row of buttons, the keys, the Controls overlay and what is remembered all come from it.
/// <para>To move a panel over to this system:</para>
/// <list type="number">
/// <item>Add its action to the section "Panels" of <see cref="GameActions"/>, and its entry here. A picture for its button is a name in tools/build_ui_icons.py.</item>
/// <item>Let its scene inherit hud_panel.tscn in place of ui_panel.tscn, set <c>_id</c> on the root, and move what was in "Margin/Content" to "Layout/Margin/Content". A scene whose root
/// has a script of its own goes into the Content of a frame as a child instead, with the theme variation "PanelContent", which draws no second background.
/// Leave out its anchors and offsets, and its heading where that only repeats the name.</item>
/// <item>In hud.tscn, make it a child of the node Panels. That is all that places it.</item>
/// <item>In its view, set <see cref="HudPanel.IsAvailable"/> where it showed and hid itself: whether this match has it, not whether it is open. It keeps following the match while it is closed.
/// Set <see cref="HudPanel.WantsAttention"/> when there is news in it, and <see cref="HudPanel.IsUrgent"/> while it has to show under "hide all".</item>
/// <item>Delete its MakeRoomFor and Place code in ArenaHudController, everything there that keeps clear of it, and its line among the bars in ArenaHudController.Panels.cs.
/// A bar that has to keep clear of open panels asks <see cref="HudPanels.Below"/> when <see cref="HudPanels.LayoutChanged"/> is raised.</item>
/// <item>What opens beside a panel and belongs to it, as a Good's panel does, is a child of the node BesidePanels in hud.tscn, and its view calls <see cref="HudPanels.PlaceBeside"/>.</item>
/// <item>Tests and tools/capture_parity.py shots that need it open call <see cref="HudPanels.Open"/> first.</item>
/// </list>
/// </summary>
public static class HudPanelTable
{
    /// <summary>The five Goods or so that the player chose, always in sight.</summary>
    public static readonly HudPanelDefinition SmallMarket = new("small_market", "Small Market", "The Goods you chose, to buy and sell one with a click. A star in the Market adds or removes one.",
        GameActions.ToggleSmallMarket, PanelPlace.TopLeft(14f, 64f))
    {
        Icon = "small_market",
        AtStart = PanelStart.Pinned,
    };

    public static readonly HudPanelDefinition Market = new("market", "Market", "Every Good that somebody has or trades, and the news of the Market. Opening it takes the keyboard.",
        GameActions.ToggleMarket, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "market",
    };

    public static readonly HudPanelDefinition Rivals = new("rivals", "Sides", "What every Side is worth, its Debt and its Shares, which you buy and sell here.",
        GameActions.ToggleRivals, PanelPlace.TopRight(14f, 64f))
    {
        Icon = "sides",
    };

    public static readonly HudPanelDefinition Deals = new("deals", "Contracts and auctions", "Contracts to sign and to deliver, the Trader, your loan, the Auction House and who owns which Patent.",
        GameActions.ToggleDeals, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "deals",
    };

    public static readonly HudPanelDefinition Schemes = new("schemes", "Back Market and Schemes", "The Schemes for sale, those you hold, and those that are at work.",
        GameActions.ToggleSchemes, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "schemes",
    };

    public static readonly HudPanelDefinition Forecasts = new("forecasts", "Forecasts", "The shock that is on and the one that is coming. You can pay to read how hard it will be.",
        GameActions.ToggleForecasts, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "forecasts",
    };

    public static readonly HudPanelDefinition Events = new("events", "Events", "What happens on the Map now, what can still come in this match, and what already did.",
        GameActions.ToggleEvents, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "events",
    };

    /// <summary>It stands on the left like the others, as whoever answers a Glade has Workers selected, whose panel is on the right.</summary>
    public static readonly HudPanelDefinition Glades = new("glades", "Glades", "The Glade you clicked, or the one that is called: what you know of it, and how to open and answer it.",
        GameActions.ToggleGlades, PanelPlace.TopLeft(206f, 64f))
    {
        Icon = "glades",
    };

    /// <summary>Only a Spectator has it. The lines of the Sides open it, one for each Side, so it has neither a button nor a key.</summary>
    public static readonly HudPanelDefinition WatchedSide = new("watched_side", "Side", "More about the Side you picked: its Faction, buildings, Stockpile, Units and Claims.", null, PanelPlace.TopLeft(206f, 64f));

    public static readonly IReadOnlyList<HudPanelDefinition> All = [Market, SmallMarket, Rivals, Deals, Schemes, Forecasts, Events, Glades, WatchedSide];

    public static HudPanelDefinition Find(string id) => All.First(panel => panel.Id == id);
}
