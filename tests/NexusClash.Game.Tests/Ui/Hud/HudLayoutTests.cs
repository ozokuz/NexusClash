using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;
using Elarans = NexusClash.Simulation.Tests.Shared.ShippedElarans;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>
/// At 1280x720 nothing the player needs leaves the screen or covers something else, at 100% and at 150%
/// UI scale: the Build cards, the selection panel at its tallest, and the Controls overlay.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HudLayoutTests
{
    private const int LayoutFrames = 4;

    private static readonly DefinitionId _clankers = new("clankers");
    private static readonly DefinitionId _shortEconomy = new("short_economy");
    private Vector2I _windowSize;
    private Node3D? _host;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    [BeforeTest]
    public void SetUp()
    {
        _windowSize = Root.Size;
        Root.Size = new Vector2I(1280, 720);
    }

    [AfterTest]
    public void TearDown()
    {
        Root.ContentScaleFactor = 1f;
        Root.Size = _windowSize;
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task TheClankersBuildCardsAreAllReachable(float uiScale)
    {
        NavSceneRoot nav = Start(_clankers, uiScale);
        MatchController match = nav.MatchController;
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        Building factory = UiTestHelper.PlacePlayerBuilding(match, BuildingIds.RobotFactory);
        MatchStaging.FinishConstruction(factory);

        selection.SelectSingleBuilding(factory);
        await AssertCardsAndPanelFit(nav, "Robot Factory");
        selection.SelectSingleUnit(match.GetUnits(SideId.Cyan)[0]);
        await AssertCardsAndPanelFit(nav, "Worker");
        selection.ReplaceWithUnits(Spawn(match, UnitIds.Worker, UnitIds.CombatRobot));
        await AssertCardsAndPanelFit(nav, "a large group");
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task TheElaransBuildCardsAreAllReachable(float uiScale)
    {
        NavSceneRoot nav = Start(Elarans.Id, uiScale);
        MatchController match = nav.MatchController;
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        AssertThat(nav.Hud!.BuildBar.Cards.Count).IsEqual(11);

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500));
        MatchStaging.FinishConstruction(UiTestHelper.PlacePlayerBuilding(match, Elarans.Barracks));

        selection.SelectSingleBuilding(match.PlayerHq!);
        await AssertCardsAndPanelFit(nav, "HQ");
        List<Unit> group = Spawn(match, Elarans.Worker, Elarans.Guard, Elarans.Mage);
        selection.SelectSingleUnit(group[^1]);
        await AssertCardsAndPanelFit(nav, "Mage");
        AssertThat(nav.Hud.SelectionView.RetrainButtons.Count).IsEqual(1);
        selection.ReplaceWithUnits(group);
        await AssertCardsAndPanelFit(nav, "a large group");
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task EveryPageOfTheBuildBarFitsInShortEconomy(float uiScale)
    {
        NavSceneRoot nav = Start(_clankers, uiScale, _shortEconomy);
        nav.Arena!.PlayerInput.Selection.SelectSingleBuilding(nav.MatchController.PlayerHq!);
        BuildBarView bar = nav.Hud!.BuildBar;
        nav.Hud.RefreshBuildMenuVisuals();
        AssertThat(bar.Tabs.Count).IsGreater(1);

        for (int page = 0; page < bar.Tabs.Count; page++)
        {
            bar.Tabs[page].InvokeClick();
            await AssertCardsAndPanelFit(nav, $"the HQ over page {page + 1}");
            foreach (UiButton tab in bar.Tabs)
            {
                AssertInside(bar.Panel.GetGlobalRect(), tab, $"tab {tab.Text}");
            }
        }
    }

    /// <summary>Combhold brings Honey, which makes the longest list of Goods there is. The UI was smaller before.</summary>
    [TestCase]
    public async Task TheMarketShowsAllItsGoodsAtOnce()
    {
        NavSceneRoot nav = Start(new DefinitionId("combhold"), 1f, _shortEconomy);
        nav.MatchController.RunTicks(1);
        nav.Hud!.Panels.Open(HudPanelTable.Market);
        nav.Hud.Market.AllButton.InvokeClick();
        MarketList market = nav.Hud.Market.Full;
        Root.ContentScaleFactor = 0.6f;
        await LayOut();
        AssertThat(market.Panel.Size.Y).IsGreater(600f);
        Root.ContentScaleFactor = 1f;
        await LayOut();

        Rect2 screen = Screen();
        AssertThat(market.Rows.Count).IsGreaterEqual(31);
        ScrollContainer list = UiTestHelper.FindAllOfType<ScrollContainer>(market.Panel).First();
        foreach (MarketRow row in market.Rows)
        {
            AssertInside(screen, row, $"row {row.Name}");
            AssertInside(list.GetGlobalRect(), row, $"row {row.Name}");
        }

        // One more Good would still fit.
        float pitch = market.Rows[1].GlobalPosition.Y - market.Rows[0].GlobalPosition.Y;
        AssertThat(market.Panel.GetGlobalRect().End.Y + pitch).IsLessEqual(nav.Hud.BuildBar.Panel.GetGlobalRect().Position.Y);
        AssertThat(market.Panel.GetGlobalRect().Intersects(nav.Hud.HudRoot.GetNode<Control>("Minimap").GetGlobalRect())).IsFalse();
    }

    /// <summary>With a stake to set, Goods to wait for and Freight to pay, it says the most it ever does.</summary>
    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task ThePlacementHintStandsBetweenThePanelsOfShortEconomy(float uiScale)
    {
        NavSceneRoot nav = Start(_clankers, uiScale, _shortEconomy);
        MatchController match = nav.MatchController;
        MatchStaging.SetGoods(match, SideId.Cyan, default);
        match.RunTicks(1);
        AssertThat(nav.Hud!.Panels.Open(HudPanelTable.Rivals)).IsTrue();
        nav.PlacementController.SetProcess(false);
        nav.PlacementController.BeginPlacement(BuildingIds.RobotFactory);
        Vector3 spot = LandStaging.FindSpot(match, SideId.Cyan, BuildingIds.RobotFactory, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))!.Value.PlacementPosition;
        nav.PlacementController.UpdatePreviewAt(spot, Vector2.Zero);
        nav.Hud.RefreshBuildMenuVisuals();
        await LayOut();

        Control hint = nav.Hud.PlacementHint.Panel;
        AssertThat(nav.Hud.PlacementHint.ActionText).Contains(PlacementHintChip.StakeText).Contains("waiting for").Contains("Freight");
        AssertInside(Screen(), hint, "the hint");
        foreach (Control panel in new Control[] { nav.Hud.Market.Small.Panel, nav.Hud.Rivals.Panel, nav.Hud.Notices })
        {
            AssertThat(panel.Visible).IsTrue();
            AssertThat(panel.GetGlobalRect().Intersects(hint.GetGlobalRect()))
                .OverrideFailureMessage($"The hint {hint.GetGlobalRect()} covers {panel.Name} {panel.GetGlobalRect()}.")
                .IsFalse();
        }
    }

    /// <summary>The list of effects makes room for an open panel, and the alerts for both.</summary>
    [TestCase]
    public async Task TheEffectsStandClearOfAnOpenPanelAndTheAlertsBelowThem()
    {
        NavSceneRoot nav = Start(_clankers, 1f, _shortEconomy);
        MatchController match = nav.MatchController;
        DefinitionId watchman = new("watchman");
        match.RunTicks(1);
        match.Simulation!.GiveScheme(SideId.Cyan, watchman);
        match.Submit(MatchOrder.PlayScheme(SideId.Cyan, watchman, match.PlayerHq!.Id));
        match.RunTicks(TickRate.TicksPerSecond);
        Control[] alerts = [nav.Hud!.HqAlertPanel, nav.Hud.BuyoutNotice.Panel];
        foreach (Control alert in alerts)
        {
            alert.Visible = true;
        }

        nav.Hud.Deals.Refresh();
        nav.Hud.Panels.Open(HudPanelTable.Deals);
        await LayOut();
        Rect2 deals = nav.Hud.Deals.Panel.GetGlobalRect();
        Rect2 effects = nav.Hud.Effects.Panel.GetGlobalRect();
        AssertThat(nav.Hud.Deals.Panel.IsVisibleInTree() && nav.Hud.Effects.Panel.IsVisibleInTree()).IsTrue();
        AssertThat(effects.Intersects(deals)).OverrideFailureMessage($"The effects {effects} lie under the panel {deals}.").IsFalse();
        foreach (Control alert in alerts)
        {
            AssertThat(alert.GetGlobalRect().Position.Y).OverrideFailureMessage($"{alert.Name} {alert.GetGlobalRect()} covers the effects {effects}.").IsGreaterEqual(effects.End.Y);
        }
    }

    [TestCase]
    public async Task TheButtonsMakeRoomForTheStockpileBarOfLongCombined()
    {
        NavSceneRoot nav = Start(Elarans.Id, 1f, new DefinitionId("long_combined"));
        ArenaHudController hud = nav.Hud!;
        nav.MatchController.RunTicks(1);
        await LayOut();
        AssertThat(hud.Panels.ButtonOf(HudPanelTable.Events).IsVisibleInTree() && hud.TradeButton.IsVisibleInTree() && hud.ResearchButton.IsVisibleInTree()).IsTrue();
        AssertClear();

        // With more numbers in it the bar is wider, and the buttons stand in two rows.
        hud.StockpileBar.Panel.CustomMinimumSize = hud.StockpileBar.Panel.Size + new Vector2(80f, 0f);
        await LayOut();
        AssertThat(Mathf.CeilToInt(hud.TopLeftButtons.GetChildren().OfType<Control>().Count(button => button.Visible) / (float)hud.TopLeftButtons.Columns)).IsEqual(2);
        AssertClear();

        void AssertClear()
        {
            Rect2 bar = hud.StockpileBar.Panel.GetGlobalRect();
            foreach (Control other in new Control[] { hud.StockpileBar.Panel, hud.HudRoot.GetNode<Control>("IdleFinder"), hud.Power })
            {
                AssertThat(hud.TopLeftButtons.GetGlobalRect().Intersects(other.GetGlobalRect())).OverrideFailureMessage($"The buttons {hud.TopLeftButtons.GetGlobalRect()} cover {other.Name} {other.GetGlobalRect()}; the bar is {bar}.").IsFalse();
            }
        }
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public async Task TheControlsOverlayKeepsItsTitleAndCloseButtonOnScreen(float uiScale)
    {
        _host = new Node3D();
        Root.AddChild(_host);
        Root.ContentScaleFactor = uiScale;
        var overlay = ControlsOverlay.Ensure(_host);
        overlay.Open();
        await LayOut();

        Rect2 screen = Screen();
        Label title = UiTestHelper.FindAllOfType<Label>(overlay.Card).First(label => label.Text == "Controls");
        AssertInside(screen, title, "the title");
        AssertInside(screen, overlay.CloseButton, "the Close button");
        AssertInside(screen, overlay.Card, "the card");

        // The last entry can be scrolled into view, above the Close button.
        Label last = UiTestHelper.FindAllOfType<Label>(overlay.Card).Last(label => label.Name == "Description");
        overlay.Scroll.EnsureControlVisible(last);
        await LayOut();
        AssertInside(overlay.Scroll.GetGlobalRect(), last, "the last entry");
        AssertThat(overlay.Scroll.GetGlobalRect().End.Y).IsLessEqual(overlay.CloseButton.GetGlobalRect().Position.Y);
    }

    private NavSceneRoot Start(DefinitionId cyan, float uiScale, DefinitionId? mode = null)
    {
        MatchSettings settings = MatchSettings.Default with { Factions = [cyan, _clankers] };
        SceneRoutes.UseMatchSettings(mode is DefinitionId named ? PresetLibrary.BuiltIn.ApplyMode(settings, named) : settings);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        Root.ContentScaleFactor = uiScale;
        return nav;
    }

    /// <summary>Ten of each of <paramref name="types"/>, in one row each: more than the panel has tiles for.</summary>
    private static List<Unit> Spawn(MatchController match, params DefinitionId[] types)
    {
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        return [.. types.SelectMany((type, row) => Enumerable.Range(0, 10)
            .Select(i => match.SpawnUnit(SideId.Cyan, type, hq + new Vector3(6f + i, 0f, 6f + (row * 1.5f)))))];
    }

    private static async Task AssertCardsAndPanelFit(NavSceneRoot nav, string selected)
    {
        await LayOut();
        Rect2 screen = Screen();
        ArenaHudController hud = nav.Hud!;
        Control panel = hud.SelectionView.Panel;
        AssertThat(hud.SelectionView.IsVisible).IsTrue();
        AssertInside(screen, panel, $"the panel of {selected}");
        foreach (BuildCard card in hud.BuildBar.Cards.Where(card => card.Button.IsVisibleInTree()))
        {
            AssertInside(screen, card.Button, $"card {card.Type}");
            AssertInside(card.Button.GetGlobalRect(), card.CostRow, $"the cost of card {card.Type}");
            if (card.MoreCostRow.Visible)
            {
                AssertInside(card.Button.GetGlobalRect(), card.MoreCostRow, $"the second cost line of card {card.Type}");
            }

            AssertThat(card.Button.GetGlobalRect().Intersects(panel.GetGlobalRect()))
                .OverrideFailureMessage($"Card {card.Type} {card.Button.GetGlobalRect()} is under the panel of {selected} {panel.GetGlobalRect()}.")
                .IsFalse();
        }
    }

    private static void AssertInside(Rect2 outer, Control inner, string name) =>
        AssertThat(outer.Grow(0.5f).Encloses(inner.GetGlobalRect()))
            .OverrideFailureMessage($"Expected {name} {inner.GetGlobalRect()} inside {outer}.")
            .IsTrue();

    /// <summary>The part of the 1280x720 window's canvas that shows, checked against the UI scale.</summary>
    private static Rect2 Screen()
    {
        Rect2 screen = Root.GetVisibleRect();
        AssertThat(screen.Size.IsEqualApprox(new Vector2(1280f, 720f) / Root.ContentScaleFactor)).IsTrue();
        return screen;
    }

    private static async Task LayOut()
    {
        for (int i = 0; i < LayoutFrames; i++)
        {
            await Root.ToSignal(Root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
