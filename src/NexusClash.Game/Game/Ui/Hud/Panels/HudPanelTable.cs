using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// The table of all panels of the HUD, in the order of their buttons. The row of buttons, the keys, the Controls overlay and what is remembered all come from it.
/// <para>To add a panel:</para>
/// <list type="number">
/// <item>Add its action to the section "Panels" of <see cref="GameActions"/>, and its entry here. A picture for its button is a name in tools/build_ui_icons.py.</item>
/// <item>Let its scene inherit hud_panel.tscn, set <c>_id</c> on the root, and put what is in it into "Layout/Margin/Content". A scene whose root
/// has a script of its own goes into the Content of a frame as a child instead, with the theme variation "PanelContent", which draws no second background.
/// Leave out its anchors and offsets, and its heading where that only repeats the name.</item>
/// <item>In hud.tscn, make it a child of the node Panels. That is all that places it.</item>
/// <item>In its view, set <see cref="HudPanel.IsAvailable"/> or do so in RefreshPanels in ArenaHudController.Panels.cs: whether this match has it, not whether it is open. It keeps following the match while it is closed.
/// Set <see cref="HudPanel.WantsAttention"/> when there is news in it.</item>
/// <item>What the player has to hear of while it is closed is a notice (<see cref="Notices.MatchNotices"/>), which also shows under "hide all" while it is loud.</item>
/// <item>No code of the HUD places a panel. A bar that has to keep clear of open panels asks <see cref="HudPanels.Below"/> when <see cref="HudPanels.LayoutChanged"/> is raised.</item>
/// <item>What opens beside a panel and belongs to it, as a Good's panel does, is a child of the node BesidePanels in hud.tscn, and its view calls <see cref="HudPanels.PlaceBeside"/>.</item>
/// <item>Tests and tools/capture_parity.py shots that need it open call <see cref="HudPanels.Open"/> first.</item>
/// </list>
/// </summary>
public static class HudPanelTable
{
    /// <summary>At the left edge, below the buttons.</summary>
    private static readonly PanelPlace _atEdge = PanelPlace.TopLeft(14f, 64f);

    /// <summary>The same, clear of the small Market where that stands at home.</summary>
    private static readonly PanelPlace _besideSmallMarket = PanelPlace.TopLeft(206f, 64f);

    private static readonly DefinitionId _shortEconomy = new("short_economy");

    /// <summary>The five Goods or so that the player chose, always in sight.</summary>
    public static readonly HudPanelDefinition SmallMarket = new("small_market", "Small Market", "The Goods you chose, to buy and sell one with a click. A star in the Market adds or removes one.",
        GameActions.ToggleSmallMarket, _atEdge)
    {
        Icon = "small_market",
        IsQuiet = true,
        PinnedIn = _shortEconomy,
    };

    public static readonly HudPanelDefinition Market = new("market", "Market", "Every Good that somebody has or trades, and the news of the Market. Opening it takes the keyboard.",
        GameActions.ToggleMarket, _besideSmallMarket)
    {
        Icon = "market",
        IsQuiet = true,
    };

    public static readonly HudPanelDefinition Rivals = new("rivals", "Sides", "What every Side is worth, its Debt and its Shares, which you buy and sell here.",
        GameActions.ToggleRivals, PanelPlace.TopRight(14f, 64f))
    {
        Icon = "sides",
    };

    public static readonly HudPanelDefinition Deals = new("deals", "Contracts and auctions", "Contracts to sign and to deliver, the Trader, your loan, the Auction House and who owns which Patent.",
        GameActions.ToggleDeals, _besideSmallMarket)
    {
        Icon = "deals",
    };

    public static readonly HudPanelDefinition Schemes = new("schemes", "Back Market and Schemes", "The Schemes for sale, those you hold, and those that are at work.",
        GameActions.ToggleSchemes, _besideSmallMarket)
    {
        Icon = "schemes",
    };

    public static readonly HudPanelDefinition Forecasts = new("forecasts", "Forecasts", "The shock that is on and the one that is coming. You can pay to read how hard it will be.",
        GameActions.ToggleForecasts, _besideSmallMarket)
    {
        Icon = "forecasts",
    };

    public static readonly HudPanelDefinition Events = new("events", "Events", "What happens on the Map now, what can still come in this match, and what already did.",
        GameActions.ToggleEvents, _besideSmallMarket)
    {
        Icon = "events",
    };

    /// <summary>It stands on the left like the others, as whoever answers a Glade has Workers selected, whose panel is on the right.</summary>
    public static readonly HudPanelDefinition Glades = new("glades", "Glades", "The Glade you clicked, or the one that is called: what you know of it, and how to open and answer it.",
        GameActions.ToggleGlades, _besideSmallMarket)
    {
        Icon = "glades",
    };

    /// <summary>The Stockpile bar has room for one row of the Goods that matter most; here are all of them.</summary>
    public static readonly HudPanelDefinition Stock = new("stock", "Stock and power", "Every Good you use or have, where it lies, and the power you make, use and store.",
        GameActions.ToggleStock, _atEdge)
    {
        Icon = "stock",
        IsQuiet = true,
    };

    public static readonly HudPanelDefinition Trade = new("trade", "Trade and votes", "Offers of Goods for Goods, your deals, and the law that all Sides vote on.",
        GameActions.ToggleTrade, _atEdge)
    {
        Icon = "trade",
    };

    public static readonly HudPanelDefinition Mood = new("mood", "Mood", "How your people feel and why, and what those who walked out ask for.",
        GameActions.ToggleMood, _atEdge)
    {
        Icon = "mood",
    };

    public static readonly HudPanelDefinition Research = new("research", "Research", "What you can learn, what you study now, and what is known of the others.",
        GameActions.ToggleResearch, _atEdge)
    {
        Icon = "research",
        IsQuiet = true,
        IsScreen = true,
    };

    public static readonly HudPanelDefinition Weather = new("weather", "Weather", "When the next Storm comes and what it does, how many of your people have a place inside, and the bell.",
        GameActions.ToggleWeather, _atEdge)
    {
        Icon = "weather",
    };

    public static readonly HudPanelDefinition Peoples = new("peoples", "Peoples", "Who else lives here, what they want, and what they think of every Side.",
        GameActions.TogglePeoples, _atEdge)
    {
        Icon = "peoples",
        IsQuiet = true,
    };

    public static readonly HudPanelDefinition Standstills = new("standstills", "What stands still", "What keeps your buildings waiting until you do something about it, and the deals that wait for you.",
        GameActions.ToggleStandstills, _atEdge)
    {
        Icon = "standstills",
    };

    public static readonly HudPanelDefinition Effects = new("effects", "Effects on your buildings", "Every Scheme, guard and shock on your buildings, with the time that is left.",
        GameActions.ToggleEffects, _besideSmallMarket)
    {
        Icon = "effects",
    };

    /// <summary>In Short Combat there is little else to see, and it always stood there.</summary>
    public static readonly HudPanelDefinition RuleStates = new("rule_states", "Faction rules", "What each Faction's own rule has going, such as an Oath or a Hoard, and what you may choose.",
        GameActions.ToggleRuleStates, PanelPlace.TopLeft(14f, 112f))
    {
        Icon = "rule_states",
        IsQuiet = true,
        PinnedIn = MatchSettings.ShortCombat,
    };

    /// <summary>Only a Spectator has it. The lines of the Sides open it, one for each Side, so it has neither a button nor a key.</summary>
    public static readonly HudPanelDefinition WatchedSide = new("watched_side", "Side", "More about the Side you picked: its Faction, buildings, Stockpile, Units and Claims.", null, _besideSmallMarket)
    {
        IsQuiet = true,
    };

    /// <summary>
    /// In the order of their buttons, so that a button stands in the same place in every mode and for whoever watches: first what several modes have, then what only one mode has, then what depends
    /// on the Factions, and at the end what only a player has. A new panel goes to the end of its line.
    /// </summary>
    public static readonly IReadOnlyList<HudPanelDefinition> All =
    [
        Events, Glades,
        Market, SmallMarket, Rivals, Deals, Schemes, Forecasts,
        Trade, Peoples, Weather, Research,
        RuleStates,
        Mood, Standstills, Effects, Stock,
        WatchedSide,
    ];

    public static HudPanelDefinition Find(string id) => All.First(panel => panel.Id == id);
}
