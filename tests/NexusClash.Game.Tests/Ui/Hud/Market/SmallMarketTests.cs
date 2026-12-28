using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Market;

/// <summary>The small Market of a Short Economy match, and what it shares with the full one (#283): trading, stars, the Good's panel, the Goods in use and the news.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SmallMarketTests
{
    private const string SettingsPath = "user://test_settings_market_283.cfg";
    private const string Clankers = "clankers";
    private const string Combhold = "combhold";

    private static readonly DefinitionId _wood = new("wood");

    private IDisposable? _isolated;
    private Vector2I _windowSize;
    private Node3D? _host;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    [BeforeTest]
    public void SetUp()
    {
        _isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        _windowSize = Root.Size;
        Root.Size = new Vector2I(1280, 720);
    }

    [AfterTest]
    public void TearDown()
    {
        LeaveMatch();
        Root.Size = _windowSize;
        _isolated?.Dispose();
    }

    [TestCase]
    public async Task APlayerStartsWithTheSmallMarketAndAWatcherWithNeither()
    {
        NavSceneRoot nav = await Start(Clankers);
        MarketPanelView market = nav.Hud!.Market;
        AssertThat(market.Small.Panel.IsVisibleInTree() && !market.Full.Panel.Visible && !nav.Hud.Ticker.Panel.Visible).IsTrue();
        AssertThat(market.Small.Goods.Count).IsEqual(FirstGoods.Count);
        AssertThat(nav.Hud.Panels.ButtonOf(HudPanelTable.SmallMarket).IsVisibleInTree() && nav.Hud.Panels.ButtonOf(HudPanelTable.Market).IsVisibleInTree()).IsTrue();

        nav.Hud.Panels.UseLayout("short_economy", isWatching: true);
        AssertThat(market.Small.Panel.Visible || market.Full.Panel.Visible).IsFalse();
    }

    /// <summary>The Goods follow from what the Faction builds first and its people use, so Factions that need different ones get different ones.</summary>
    [TestCase]
    public async Task ItStartsWithWhatTheFactionNeedsFirst()
    {
        NavSceneRoot nav = await Start(Combhold);
        MatchConfig config = nav.MatchController.Config;
        DefinitionId[] traded = [.. nav.MatchController.LastView!.Market!.Goods.Select(good => good.Good)];

        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            IReadOnlyList<DefinitionId> first = FirstGoods.Of(config, side, traded);
            FactionRecord faction = config.PlayedFactionOf(side);
            AssertThat(first.Distinct().Count()).IsEqual(FirstGoods.Count);
            AssertThat(first).Contains(config.GetBuildingCost(faction.BotPlan!.Opening.First(faction.Buildings.Contains)).First(cost => cost.Amount > 0).Good);
            if (faction.Upkeep is { } upkeep)
            {
                AssertThat(first[0]).IsEqual(upkeep.Good);
            }
        }

        AssertThat(FirstGoods.Of(config, SideId.Cyan, traded).ToHashSet().SetEquals(FirstGoods.Of(config, SideId.Orange, traded))).IsFalse();
    }

    [TestCase]
    public async Task ItTradesByClickAndByKey()
    {
        NavSceneRoot nav = await Start(Clankers);
        MarketPanelView market = nav.Hud!.Market;
        MarketRow row = RowOf(market.Small, _wood);
        int before = WoodOf(nav);

        row.BuyButton!.InvokeClick();
        row.BuyButton!.InvokeClick();
        Play(nav);
        row.SellButton!.InvokeClick();
        Play(nav);
        AssertThat(WoodOf(nav)).IsEqual(before + 1);
        AssertThat(market.Picked).IsNull();

        Press(Key.F4);
        AssertThat(market.HasKeys && !market.Full.Panel.Visible).IsTrue();
        for (int i = 0; i < market.Small.Goods.Count && market.Picked != _wood; i++)
        {
            Press(Key.Down);
        }

        Press(Key.Right);
        Play(nav);
        AssertThat(WoodOf(nav)).IsEqual(before + 2);
        Press(Key.F4);
        AssertThat(market.HasKeys || market.GoodPanel.Panel.Visible).IsFalse();
        AssertThat(market.Small.Panel.IsVisibleInTree()).IsTrue();
    }

    [TestCase]
    public async Task WhileEverythingIsHiddenNoKeyTrades()
    {
        NavSceneRoot nav = await Start(Clankers);
        MarketPanelView market = nav.Hud!.Market;
        Press(Key.F4);
        market.Pick(_wood);
        int before = WoodOf(nav);

        Press(Key.F2);
        await Frames();
        AssertThat(market.IsInGroup(UiGroups.KeyboardHolder)).IsFalse();
        Press(Key.Right);
        Play(nav);
        AssertThat(WoodOf(nav)).IsEqual(before);

        Press(Key.F2);
        Press(Key.Right);
        Play(nav);
        AssertThat(WoodOf(nav)).IsEqual(before + 1);
    }

    [TestCase]
    public async Task StarsChooseItsGoodsAndAreRememberedForTheFaction()
    {
        NavSceneRoot nav = await Start(Clankers);
        MarketPanelView market = nav.Hud!.Market;
        nav.Hud.Panels.Open(HudPanelTable.Market);
        market.AllButton.InvokeClick();
        DefinitionId added = market.Full.Goods.First(good => market.Small.Rows.All(row => row.Good != good.Id)).Id;

        Star(market, added);
        Star(market, _wood);
        DefinitionId[] chosen = [.. market.Small.Goods.Select(good => good.Id)];
        AssertThat(chosen).Contains(added).NotContains(_wood);

        LeaveMatch();
        GameSettings.From(null)!.Reload();
        nav = await Start(Clankers);
        AssertThat(nav.Hud!.Market.Small.Goods.Select(good => good.Id)).ContainsExactly(chosen);
        LeaveMatch();
        nav = await Start(Combhold);
        AssertThat(nav.Hud!.Market.Small.Goods.Count).IsEqual(FirstGoods.Count);
        AssertThat(GameSettings.From(null)!.StarsOf(Combhold)).IsNull();
    }

    /// <summary>That a rival has a Good which nobody traded is not for the player to know.</summary>
    [TestCase]
    public async Task TheFullMarketListsAGoodOnceItIsInUseAndKeepsIt()
    {
        NavSceneRoot nav = await Start(Clankers);
        MatchController match = nav.MatchController;
        MarketPanelView market = nav.Hud!.Market;
        nav.Hud.Panels.Open(HudPanelTable.Market);
        int all = match.LastView!.Market!.Goods.Count;
        DefinitionId[] unused = [.. match.LastView.Market.Goods.Select(good => good.Good).Where(good => market.Full.Goods.All(shown => shown.Id != good))];
        AssertThat(unused.Length).IsGreater(1);

        MatchStaging.SetGoods(match, SideId.Orange, [new GoodAmount(unused[0], 50)]);
        Play(nav);
        AssertThat(IsListed(unused[0])).IsFalse();
        match.Submit(MatchOrder.SellGood(SideId.Orange, unused[0], 5));
        Play(nav);
        AssertThat(IsListed(unused[0])).IsTrue();

        MatchStaging.SetGoods(match, SideId.Cyan, [new GoodAmount(unused[1], 5)]);
        Play(nav);
        MatchStaging.SetGoods(match, SideId.Cyan, default);
        Play(nav);
        AssertThat(IsListed(unused[1])).IsTrue();

        market.AllButton.InvokeClick();
        AssertThat(market.Full.Goods.Count).IsEqual(all);

        // Once every Good is in use there is nothing left to switch to, and what stands beside the switch stays.
        await Frames();
        Rect2 room = market.AllButton.GetParent<Control>().GetGlobalRect();
        AssertThat(market.AllButton.IsVisibleInTree()).IsTrue();
        MatchStaging.SetGoods(match, SideId.Cyan, [.. unused.Select(good => new GoodAmount(good, 1))]);
        Play(nav);
        await Frames();
        AssertThat(market.AllButton.IsVisibleInTree()).IsFalse();
        AssertThat(market.AllButton.GetParent<Control>().GetGlobalRect()).IsEqual(room);

        bool IsListed(DefinitionId good) => market.Full.Rows.Any(row => row.Good == good);
    }

    /// <summary>Nobody trades at a line until the price is there, but the player finds their own again.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AStandingLineListsAGoodOnlyForItsOwner(bool isOwn)
    {
        NavSceneRoot nav = await Start(Clankers, isOwn ? MatchSeats.HostVsBot : MatchSeats.BotVsBot);
        MatchController match = nav.MatchController;
        MarketList full = nav.Hud!.Market.Full;
        nav.Hud.Panels.Open(HudPanelTable.Market);
        await Frames();
        DefinitionId unused = match.LastView!.Market!.Goods.Select(good => good.Good).First(good => full.Goods.All(shown => shown.Id != good));

        LanTestHelper.SubmitAsGuest(match, SideId.Cyan, MatchOrder.SetSellLine(SideId.Cyan, unused, 5, Credits.Of(900)));
        Play(nav);
        AssertThat(match.LastView!.SideOf(SideId.Cyan)!.MarketLines!.Any(line => line.Good == unused)).IsTrue();
        AssertThat(full.Goods.Any(good => good.Id == unused)).IsEqual(isOwn);
    }

    [TestCase]
    public async Task AGoodsPanelStandsBesideTheMarketItWasPickedInAndClosesWithIt()
    {
        NavSceneRoot nav = await Start(Clankers);
        MarketPanelView market = nav.Hud!.Market;
        foreach ((MarketList list, HudPanelDefinition panel) in new[] { (market.Small, HudPanelTable.SmallMarket), (market.Full, HudPanelTable.Market) })
        {
            nav.Hud.Panels.Open(panel);
            RowOf(list, _wood).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
            Rect2 place = market.GoodPanel.Panel.GetGlobalRect();
            AssertThat(market.GoodPanel.Panel.IsVisibleInTree()).IsTrue();
            AssertThat(place.Intersects(list.Panel.GetGlobalRect())).IsFalse();
            AssertThat(place.HasPoint(Root.GetVisibleRect().GetCenter())).OverrideFailureMessage($"{place} covers the middle beside {list.Panel.GetGlobalRect()}.").IsFalse();
            AssertThat(Root.GetVisibleRect().Encloses(place)).IsTrue();

            nav.Hud.Panels.Close(panel);
            AssertThat(market.GoodPanel.Panel.Visible).IsFalse();
        }
    }

    [TestCase]
    public async Task ThePinnedNewsStandOnTheirOwnAndAreRemembered()
    {
        NavSceneRoot nav = await Start(Clankers);
        nav.Hud!.Market.PinTickerButton.InvokeClick();
        AssertThat(nav.Hud.Ticker.Panel.IsVisibleInTree() && !nav.Hud.Market.Full.Panel.Visible).IsTrue();

        nav.Hud.Panels.UseLayout("short_economy", isWatching: true);
        AssertThat(nav.Hud.Ticker.Panel.Visible).IsFalse();
        GameSettings.From(null)!.Reload();
        nav.Hud.Panels.UseLayout("short_economy", isWatching: false);
        AssertThat(nav.Hud.Ticker.Panel.Visible).IsTrue();
        GameSettings.From(null)!.ResetPanels();
        AssertThat(nav.Hud.Ticker.Panel.Visible).IsFalse();
    }

    private async Task<NavSceneRoot> Start(string faction, MatchSeats? seats = null)
    {
        MatchSettings settings = MatchSettings.Default with { Seats = seats ?? MatchSeats.HostVsBot, Factions = [new DefinitionId(faction), new DefinitionId("elarans")] };
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId("short_economy")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        Play(nav);
        await Frames();
        return nav;
    }

    private void LeaveMatch()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
            _host = null;
            TestSceneRoutes.Reset();
        }
    }

    private static void Star(MarketPanelView market, DefinitionId good) => RowOf(market.Full, good).StarButton!.EmitSignal(BaseButton.SignalName.Pressed);

    private static MarketRow RowOf(MarketList list, DefinitionId good) => list.Rows.Single(row => row.Good == good);

    private static int WoodOf(NavSceneRoot nav) => nav.MatchController.Simulation!.Goods.Available(nav.MatchController.LocalSide, GoodsContext.SideWide, _wood);

    private static void Play(NavSceneRoot nav)
    {
        nav.MatchController.RunTicks(1);
        nav.Hud!.Market.Refresh();
    }

    private static void Press(Key key)
    {
        foreach (bool isPressed in new[] { true, false })
        {
            Root.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = isPressed });
        }
    }

    private static async Task Frames()
    {
        for (int i = 0; i < 4; i++)
        {
            await Root.ToSignal(Root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
