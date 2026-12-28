using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Tools;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>
/// The HUD is authored in hud.tscn: its panels are nodes of the packed scene, and the authored Stockpile entries, build cards and queue slots cover their catalogs.
/// </summary>
[TestSuite]
public sealed class HudSceneTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HudSceneAuthorsItsPanels()
    {
        SceneState state = GD.Load<PackedScene>(ArenaHudController.ScenePath).GetState();
        Dictionary<string, List<string>> layers = [];
        for (int i = 0; i < state.GetNodeCount(); i++)
        {
            string layer = state.GetNodePath(i, true).ToString();
            layers[layer] = [.. layers.GetValueOrDefault(layer, []), state.GetNodeName(i)];
        }

        // "Hide all" leaves the last one, and the panels lie between what they cover and what covers them.
        AssertThat(layers["./Panels"]).ContainsExactly("MarketPanel", "SmallMarketPanel", "RivalsPanel", "DealsPanel", "SchemesPanel", "ForecastsPanel", "EventsPanel", "GladesPanel", "WatchedSidePanel");
        AssertThat(layers["./ArenaHUDTop"]).ContainsExactly(
            "ResearchScreen", "CursorMessage", "CursorHint", "NoticeLine", "TheftNotice", "BuyoutNotice", "NewsNotice", "FirstMatchHint", "MatchResultBanner", "SelectionBox");
        AssertThat(layers["./Urgent"]).ContainsExactly("HqAlertBanner", "NoticeList");
        AssertThat(layers["./ArenaHUD"]).ContainsExactly(
            "FlowView", "StandstillSigns", "StockpileBar", "SideLines", "InputMode", "BuildBar", "PlacementHint", "PlaybackBar", "SelectionPanel", "Minimap", "TopLeftButtons",
            "IdleFinder", "PowerPanel", "RuleStates", "AlarmList", "Ticker", "EffectsList", "MatchTimer", "WeatherPanel", "StormBoard", "MoodPanel", "TradePanel", "OfferCard", "PeoplesPanel", "AssemblyCard");
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task TopLeftPanelsSitOnScreenWithoutOverlapping()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            ArenaHudController hud = nav.Hud!;
            var tree = (SceneTree)Engine.GetMainLoop();
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            Control buttons = hud.TopLeftButtons;
            var idle = (Control)hud.HudRoot.FindChild("IdleFinder", true, false);
            Control hint = hud.PlacementHint.Panel;
            float hudWidth = hud.HudRoot.Size.X;

            // The Idle finder sits under the Pause and Controls buttons, not on top of them.
            AssertThat(idle.GetGlobalRect().Intersects(buttons.GetGlobalRect())).IsFalse();
            AssertThat(idle.GlobalPosition.X).IsGreaterEqual(0f);
            AssertThat(idle.GlobalPosition.Y).IsGreaterEqual(buttons.GetGlobalRect().End.Y);

            // The placement hint is centred under the Stockpile bar and fully on screen.
            AssertThat(hint.GetGlobalRect().GetCenter().X).IsEqualApprox(hudWidth / 2f, 1f);
            AssertThat(hint.GlobalPosition.X).IsGreaterEqual(0f);
            AssertThat(hint.GetGlobalRect().Intersects(idle.GetGlobalRect())).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task VisibleHudPanelsStayInViewportBoundsWithoutOverlapping()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            ArenaHudController hud = nav.Hud!;
            var tree = (SceneTree)Engine.GetMainLoop();
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            Rect2 viewportRect = hud.HudRoot.GetGlobalRect();
            string[] staticPanelNames = ["StockpileBar", "BuildBar", "Minimap", "TopLeftButtons", "IdleFinder", "MatchTimer"];
            List<(string Name, Rect2 Rect)> visiblePanels = new();

            foreach (string name in staticPanelNames)
            {
                if (hud.HudRoot.FindChild(name, true, false) is not Control panel || !panel.IsVisibleInTree())
                {
                    continue;
                }

                Rect2 rect = panel.GetGlobalRect();
                AssertThat(rect.Size.X).IsGreater(0f);
                AssertThat(rect.Size.Y).IsGreater(0f);
                AssertThat(rect.Position.X).IsGreaterEqual(viewportRect.Position.X - 1f);
                AssertThat(rect.Position.Y).IsGreaterEqual(viewportRect.Position.Y - 1f);
                AssertThat(rect.End.X).IsLessEqual(viewportRect.End.X + 1f);
                AssertThat(rect.End.Y).IsLessEqual(viewportRect.End.Y + 1f);

                foreach ((string otherName, Rect2 otherRect) in visiblePanels)
                {
                    AssertThat(rect.Intersects(otherRect))
                        .OverrideFailureMessage($"HUD panels '{name}' ({rect}) and '{otherName}' ({otherRect}) overlap.")
                        .IsFalse();
                }

                visiblePanels.Add((name, rect));
            }

            AssertThat(visiblePanels.Count).IsGreaterEqual(5);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchTimerShowsSimulatedMatchTimeNotFrameTime()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            ArenaHudController hud = nav.Hud!;
            MatchFlowController flow = nav.MatchFlow!;
            MatchController match = nav.MatchController;
            match.SimulationSpeed = 0f;
            var timer = (Label)hud.HudRoot.FindChild("MatchTimerText");
            AssertThat(timer.Text).IsEqual("00:00");

            // Frame time alone (a stopped or paused clock) leaves the timer where it is.
            flow._Process(59.75);
            hud._Process(0);
            AssertThat(timer.Text).IsEqual("00:00");

            match.RunTicks(TickRate.TicksPerSecond * 2 + 1);
            hud._Process(0);
            AssertThat(flow.MatchElapsedSeconds).IsEqual(match.ElapsedSeconds);
            AssertThat(timer.Text).IsEqual("00:02");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AuthoredEntriesCardsAndSlotsCoverTheirCatalogs()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            ArenaHudController hud = nav.Hud!;
            AssertThat(hud.Layer).IsEqual(10);
            AssertThat(hud.ProcessMode).IsEqual(Node.ProcessModeEnum.Always);
            AssertThat(hud.PauseButton.IconRect!.Texture).IsEqual(UiIcons.Get(UiIcon.Pause));
            AssertThat(hud.ControlsButton.Text).IsEqual("?");

            AssertThat(hud.StockpileBar.ShownGroups.Single())
                .ContainsExactly(ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal, ShippedGoods.Metal, ShippedGoods.Ammo);

            List<DefinitionId> cards = new();
            foreach (NexusClash.Ui.Hud.BuildBar.BuildCard card in hud.BuildBar.Cards)
            {
                cards.Add(card.Type);
            }

            AssertThat(cards).ContainsExactly(nav.Arena!.MatchController.Config.FactionOf(SideId.Cyan).Buildings.ToArray());

            ProductionBuildingPanelView factory = hud.SelectionView.FactoryPanel;
            for (int i = 0; i < ProductionBuildingPanelView.SlotCount; i++)
            {
                AssertThat(factory.Slot(i).Name.ToString()).IsEqual($"Slot_{i}");
            }

            AssertThat(factory.QueueButton(UnitIds.Worker).Button.Badge!.Key).IsEqual(ControlBindings.Current.Label(GameActions.QueueWorker));
            AssertThat(factory.QueueButton(UnitIds.CombatRobot).Button.Badge!.Key).IsEqual(ControlBindings.Current.Label(GameActions.QueueCombatUnit));
            AssertThat(factory.ProductionPauseButton.Badge!.Key).IsEqual("P");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
