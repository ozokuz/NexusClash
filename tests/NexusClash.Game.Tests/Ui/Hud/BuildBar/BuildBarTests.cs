using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.BuildBar;

/// <summary>
/// GdUnit4 port of Unity's BuildBarVerifier: 1-7 bindings, 7 rendered build preview PNGs,
/// 7 cards in catalog order, live affordability, unaffordable amber placement + chip,
/// 1-7 / Shift behavior, and live tooltips.
/// </summary>
[TestSuite]
public sealed class BuildBarTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void BuildPreviewImagesExistWithCorrectSizeAndTransparentBackground()
    {
        BuildPreviewSet.ClearCache();
        foreach (DefinitionId type in BuildingCatalog.Default.Buildable)
        {
            string absPath = GameProjectFiles.GlobalizePath(BuildPreviewSet.ResourcePathFor(type));
            AssertThat(File.Exists(absPath)).IsTrue();

            Texture2D tex = BuildPreviewSet.Get(type)!;
            AssertThat(tex).IsNotNull();
            AssertThat(tex.GetWidth()).IsEqual(BuildPreviewSet.PreviewWidth);
            AssertThat(tex.GetHeight()).IsEqual(BuildPreviewSet.PreviewHeight);
        }

        // Transparent corners, an opaque building in the centre, and the teal of its Side on it
        Image img = new();
        string woodAbs = GameProjectFiles.GlobalizePath(BuildPreviewSet.ResourcePathFor(BuildingIds.WoodStation));
        AssertThat(img.Load(woodAbs)).IsEqual(Error.Ok);
        AssertThat(img.GetPixel(1, 1).A).IsLess(0.01f);
        Color center = img.GetPixel(img.GetWidth() / 2, img.GetHeight() / 2);
        AssertThat(center.A).IsGreater(0.95f);
        int teal = 0;
        for (int y = 0; y < img.GetHeight(); y++)
        {
            for (int x = 0; x < img.GetWidth(); x++)
            {
                Color pixel = img.GetPixel(x, y);
                teal += pixel.A > 0.95f && pixel.B > pixel.R + 0.3f ? 1 : 0;
            }
        }

        AssertThat(teal).IsGreater(img.GetWidth());
    }

    [TestCase]
    [RequireGodotRuntime]
    public void BuildBarCardsAffordabilityPlacementAndTooltipsWork()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController flow = nav.MatchFlow!;
            ArenaHudController hud = nav.Hud!;
            BuildingPlacementController placement = nav.Arena!.PlacementController;
            HumanPlayerInput input = nav.Arena!.PlayerInput;

            BuildBarView bar = hud.BuildBar;
            DefinitionId[] buildables = [.. match.Config.FactionOf(SideId.Cyan).Buildings];
            AssertThat(bar.Cards.Count).IsEqual(10);
            for (int i = 0; i < buildables.Length; i++)
            {
                BuildCard card = bar.Cards[i];
                AssertThat(card.Type).IsEqual(buildables[i]);
                AssertThat(card.Button.Name.ToString()).IsEqual($"BuildBtn_{buildables[i]}");
                AssertThat(card.Preview.Texture).IsEqual(BuildPreviewSet.Get(buildables[i]));
                AssertThat(card.CostRow).IsNotNull();
            }

            AssertThat(hud.PassingNotice.BottomOffset).IsGreaterEqual(bar.TopEdge + 4f);
            AssertThat(hud.PlacementHint.IsVisible).IsFalse();

            // Live affordability
            BuildCard woodCard = bar.CardFor(BuildingIds.WoodStation)!;
            GoodAmounts cost = match.Config!.GetBuildingCost(BuildingIds.WoodStation);
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
            hud.RefreshBuildMenuVisuals();
            Color affordableBg = woodCard.Button.BaseColor;
            AssertThat(woodCard.IsAffordable).IsTrue();

            match.SetGoods(SideId.Cyan, ShippedGoods.Of(cost.Wood, cost.Ore - 3));
            hud.RefreshBuildMenuVisuals();
            AssertThat(woodCard.IsAffordable).IsFalse();
            AssertThat(woodCard.CostRow.IsShort(ShippedGoods.Ore)).IsTrue();
            AssertThat(woodCard.CostRow.IsShort(ShippedGoods.Wood)).IsFalse();
            AssertThat(woodCard.CostRow.AmountColor(ShippedGoods.Ore)).IsEqual(UiTheme.Red);
            AssertThat(woodCard.Button.BaseColor).IsNotEqual(affordableBg);
            AssertThat(woodCard.Button.Interactable).IsTrue();

            // Unaffordable placement: amber ghost + waiting chip + refused click + auto recovery
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(cost.Wood, 0));
            Vector3 spot = UiTestHelper.FindSpot(match, BuildingIds.WoodStation, Vector3.Zero);
            Vector2 pointer = new(500f, 300f);

            woodCard.Button.InvokeClick();
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(placement.ActiveBuildingType).IsEqual(BuildingIds.WoodStation);
            AssertThat(woodCard.IsActive).IsTrue();
            AssertThat(woodCard.Ring.Visible).IsTrue();
            AssertThat(hud.PlacementHint.IsVisible).IsTrue();
            AssertThat(hud.PlacementHint.IsWaiting).IsTrue();
            AssertThat(hud.PlacementHint.ActionText).IsEqual($"waiting for {cost.Ore} Ore");
            AssertThat(hud.PlacementHint.ActionColor).IsEqual(UiTheme.Amber);
            AssertThat(hud.HqAlertPanel.OffsetTop).IsGreater(100f);

            placement.UpdatePreviewAt(spot, pointer);
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.WaitingForGoods);
            AssertThat(hud.CursorMessage.IsVisible).IsFalse();

            AssertThat(placement.TryConfirmPlacementAt(spot, pointer)).IsFalse();
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(hud.CursorMessage.IsFlashing).IsTrue();
            hud.CursorMessage.HideNow();

            // Goods arrive -> chip switches back to ready, click places building
            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, cost.Ore);
            hud.RefreshBuildMenuVisuals();
            AssertThat(hud.PlacementHint.IsWaiting).IsFalse();
            AssertThat(hud.PlacementHint.ActionText).StartsWith(PlacementHintChip.ReadyText).Contains("Wood known in reach");
            placement.UpdatePreviewAt(spot, pointer);
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Valid);
            AssertThat(placement.TryConfirmPlacementAt(spot, pointer)).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(hud.PlacementHint.IsVisible).IsFalse();

            // In building mode 1-7 pick/switch/cancel, Shift keep placing, ignored while paused
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
            input.HandleHotkey(GameActions.BuildingMode, false, match);
            AssertThat(input.HandleHotkey(Key.Key3, false, match)).IsTrue();
            AssertThat(placement.ActiveBuildingType).IsEqual(BuildingIds.CrystalStation);
            AssertThat(input.HandleHotkey(Key.Key7, false, match)).IsTrue();
            AssertThat(placement.ActiveBuildingType).IsEqual(BuildingIds.Turret);
            AssertThat(input.HandleHotkey(Key.Key7, false, match)).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();

            flow.PauseMatch();
            AssertThat(input.HandleHotkey(Key.Key1, false, match)).IsFalse();
            AssertThat(placement.IsPlacing).IsFalse();
            flow.ResumeMatch();

            // Tooltips
            GoodAmounts metalCost = match.Config!.GetBuildingCost(BuildingIds.MetalFactory);
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(metalCost.Wood, 0));
            BuildCard metalCard = bar.CardFor(BuildingIds.MetalFactory)!;
            TooltipContent? tip = metalCard.Tooltip.GetContent();
            AssertThat(tip!.Title).IsEqual("Metal Factory");
            AssertThat(tip.Hotkey).IsEqual("4");
            AssertThat(tip.Warning).IsEqual($"Need {metalCost.Ore} more Ore");

            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, metalCost.Ore);
            hud.RefreshBuildMenuVisuals();
            tip = metalCard.Tooltip.GetContent();
            AssertThat(string.IsNullOrEmpty(tip!.Warning)).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    /// <summary>Long Combined groups its buildings its own way: each is on one page, no kind runs over two, and every tab fits in the bar beside the cards, also with the pages that are still empty.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void LongCombinedHasAPageForEachKindOfBuilding()
    {
        var longCombined = new DefinitionId("long_combined");
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, longCombined));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchConfig config = nav.MatchController.Config;
            nav.Hud!.RefreshBuildMenuVisuals();
            BuildBarView bar = nav.Hud.BuildBar;
            BuildMenu menu = config.BuildMenuOf(SideId.Cyan);

            AssertThat(string.Join(", ", menu.Pages.Select(page => page.Title))).IsEqual(string.Join(", ", MatchConfig.FindMode(longCombined)!.BuildPages.Select(page => page.Title)));
            AssertThat(menu.Pages.SelectMany(page => page.Buildings).ToHashSet()).HasSize(config.BuildableBy(SideId.Cyan).Count + RoadTools.All.Count);
            int gathering = menu.PageOf(BuildingIds.WoodStation);
            AssertThat(menu.PageOf(new DefinitionId("berries_station"))).IsEqual(gathering);
            AssertThat(menu.PageOf(BuildingIds.OreStation)).IsNotEqual(gathering);
            AssertThat(menu.PageOf(new DefinitionId("depot"))).IsNotEqual(menu.PageOf(new DefinitionId("pylon")));
            AssertThat(bar.Tabs.Count).IsEqual(menu.Pages.Count);
            AssertThat(bar.Panel.GetCombinedMinimumSize().Y).IsLessEqual(bar.TopEdge - BuildBarView.BottomOffset);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    /// <summary>Whoever plays it, and in whichever world: every page says what is on it, and none runs over into a second one.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryFactionHasNamedPagesInEveryWorldOfLongCombined()
    {
        MatchSettings longCombined = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined"));
        List<string> wrong = [];
        foreach (DefinitionId world in new[] { new DefinitionId("forest_world"), new DefinitionId("mineral_planet") })
        {
            foreach (FactionDefinition faction in MatchConfig.AvailableFactions)
            {
                var config = MatchConfig.LoadDefault();
                (longCombined with { Environment = world, Factions = [new(faction.Id), new(faction.Id)] }).ApplyTo(config, MatchConfig.LoadDefaultRules());
                IReadOnlyList<BuildPage> pages = config.BuildMenuOf(SideId.Cyan).Pages;
                string[] titles = [.. pages.Select(page => page.Title)];
                if (pages.Count > GameActions.PickBuilding.Count || titles.Any(title => title.Length == 0 || title.Any(char.IsDigit)))
                {
                    wrong.Add($"{faction.Id} in {world}: {string.Join(", ", pages.Select(page => $"{page.Title} {page.Buildings.Count}"))}");
                }
            }
        }

        AssertThat(string.Join("\n", wrong)).IsEmpty();
    }

    /// <summary>Short Economy has more buildings than there are keys, so in building mode a page comes first, which a right-click or the end of building mode closes.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void WithMoreBuildingsThanKeysAPageComesFirstAndARightClickClosesIt()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.MatchController;
            nav.Hud!.RefreshBuildMenuVisuals();
            BuildBarView bar = nav.Hud.BuildBar;
            HumanPlayerInput input = nav.Arena!.PlayerInput;
            var glassworks = new DefinitionId("glassworks");
            BuildCard card = bar.CardFor(glassworks)!;
            AssertThat(card.Button.Visible).IsFalse();
            string[] keys = card.Tooltip.GetContent()!.Hotkey!.Split(' ');
            AssertThat(keys.Length).IsEqual(3);

            UiHotkeyBadge tab = UiTestHelper.FindAllOfType<UiHotkeyBadge>(bar.Tabs[bar.Tabs.Count - 1])[0];
            AssertThat(tab.Visible || card.Badge.Visible).IsFalse();
            AssertThat(nav.Hud.InputMode.ModeText).IsEqual("Combat mode");

            AssertThat(input.HandleHotkey(GameActions.BuildingMode, false, match)).IsTrue();
            AssertThat(nav.Hud.InputMode.ModeText).IsEqual("Building mode");
            AssertThat(tab.Visible && !card.Badge.Visible).IsTrue();
            AssertThat(input.HandleHotkey(OS.FindKeycodeFromString(keys[1]), false, match)).IsTrue();
            AssertThat(card.Button.Visible).IsTrue();
            AssertThat(!tab.Visible && card.Badge.Visible).IsTrue();
            AssertThat(bar.CardFor(BuildingIds.Hq)!.Button.Visible).IsFalse();
            AssertThat(nav.Arena.PlacementController.IsPlacing).IsFalse();
            AssertThat(input.HandleHotkey(OS.FindKeycodeFromString(keys[2]), false, match)).IsTrue();
            AssertThat(nav.Arena.PlacementController.ActiveBuildingType).IsEqual(glassworks);
            AssertThat(card.Tooltip.GetContent()!.Hotkey).IsEqual(keys[2]);

            MatchFlowController flow = nav.MatchFlow!;
            BuildKeys open = input.BuildKeys;
            flow.HandleEscapePressed();
            AssertThat(flow.IsPaused).IsTrue();
            flow.HandleEscapePressed();
            AssertThat(nav.Arena.PlacementController.IsPlacing).IsTrue();
            AssertThat(input.BuildKeys).IsEqual(open);
            nav.Arena.PlacementController.CancelPlacement();

            // The keys that a card of another page names lead there from the open one.
            input.Selection.Clear();
            var hqKeys = bar.CardFor(BuildingIds.Hq)!.Tooltip.GetContent()!.Hotkey!.Split(' ');
            foreach (string key in hqKeys)
            {
                AssertThat(input.HandleHotkey(OS.FindKeycodeFromString(key), false, match)).IsTrue();
            }

            AssertThat(nav.Arena.PlacementController.ActiveBuildingType).IsEqual(BuildingIds.Hq);
            nav.Arena.PlacementController.CancelPlacement();
            input._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
            AssertThat(input.BuildKeys).IsEqual(new BuildKeys(true, null));
            input.ToggleBuildingMode();

            // The page that shows doesn't matter to the keys of combat mode; in building mode a click opens it for the numbers.
            bar.Tabs[0].InvokeClick();
            AssertThat(bar.CardFor(BuildingIds.Hq)!.Button.Visible).IsTrue();
            AssertThat(card.Tooltip.GetContent()!.Hotkey).IsEqual(string.Join(' ', keys));
            input.ToggleBuildingMode();
            bar.Tabs[0].InvokeClick();
            AssertThat(input.BuildKeys.OpenPage).IsEqual(0);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
            TestSceneRoutes.Reset();
        }
    }

    /// <summary>A click on the HUD must not take the keys along: Tab, Space and Enter would else go to the button.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public async Task TheModeKeyReachesTheGameAfterAClickOnTheHud()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            await nav.ToSignal(nav.GetTree(), SceneTree.SignalName.ProcessFrame);
            Viewport viewport = nav.GetViewport();
            UiButton button = nav.Hud!.BuildBar.Cards[0].Button;
            Vector2 at = button.GetGlobalRect().GetCenter();
            viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, inLocalCoords: true);
            foreach (bool pressed in new[] { true, false })
            {
                viewport.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at }, inLocalCoords: true);
            }

            AssertThat(nav.PlacementController.IsPlacing).IsTrue();
            AssertThat(viewport.GuiGetFocusOwner()).IsNull();
            viewport.PushInput(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = true });
            AssertThat(nav.PlayerInput.BuildKeys.IsBuilding).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
