using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Panels;

/// <summary>The panels of the HUD by mouse and keyboard, and what is remembered of them (#282), on the panel of the Sides.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HudPanelsTests
{
    private const string SettingsPath = "user://test_settings_panels_282.cfg";

    private System.IDisposable? _isolated;
    private Vector2I _windowSize;
    private Node3D? _host;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    private static GameSettings Settings => GameSettings.From(null)!;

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
    public async Task ItsKeyAndItsButtonOpenAPanelAndEscapeOnlyTogglesThePauseMenu()
    {
        NavSceneRoot nav = await Start();
        HudPanels panels = nav.Hud!.Panels;
        HumanPlayerInput input = nav.Arena!.PlayerInput;
        AssertThat(panels.IsOpen(HudPanelTable.Rivals)).IsFalse();

        Press(Key.S);
        AssertThat(nav.Hud.Rivals.Panel.IsVisibleInTree()).IsTrue();
        Press(Key.S);
        AssertThat(nav.Hud.Rivals.Panel.Visible).IsFalse();

        input.ToggleBuildingMode();
        panels.ButtonOf(HudPanelTable.Rivals).InvokeClick();
        Press(Key.Escape);
        AssertThat(nav.MatchFlow!.IsPaused).IsTrue();
        Press(Key.Escape);
        AssertThat(nav.MatchFlow.IsPaused).IsFalse();
        AssertThat(panels.IsOpen(HudPanelTable.Rivals)).IsTrue();
        AssertThat(input.BuildKeys.IsBuilding).IsTrue();
    }

    /// <summary>One that is pinned in this mode, for whoever plays.</summary>
    [TestCase]
    public async Task APanelPinnedInTheModeStartsOpenForThePlayerAndClosedForAWatcher()
    {
        HudPanels panels = (await Start()).Hud!.Panels;
        AssertThat(panels.IsOpen(HudPanelTable.SmallMarket) && panels.IsPinned(HudPanelTable.SmallMarket)).IsTrue();
        panels.UseLayout("short_economy", isWatching: true);
        AssertThat(panels.IsOpen(HudPanelTable.SmallMarket)).IsFalse();
    }

    [TestCase]
    public async Task ItsButtonTellsItsNameAndTheKeyItHasNowRightBelowTheRow()
    {
        NavSceneRoot nav = await Start();
        UiButton button = nav.Hud!.Panels.ButtonOf(HudPanelTable.Rivals);
        TooltipService tooltips = TooltipService.FromMainLoop()!;
        AssertThat(Hovered().Title).IsEqual(HudPanelTable.Rivals.Name);
        AssertThat(Hovered().Hotkey).IsEqual(ControlBindings.Current.Label(GameActions.ToggleRivals)).IsNotEmpty();
        Rect2 row = nav.Hud.TopLeftButtons.GetGlobalRect();
        AssertThat(tooltips.ViewPanel!.Position.Y).IsBetween(row.End.Y, row.End.Y + 10f);

        ControlBindings.Current.Set(GameActions.ToggleRivals, [Key.F12]);
        AssertThat(Hovered().Hotkey).IsEqual("F12");
        ControlBindings.Current.Set(GameActions.ToggleRivals, []);
        AssertThat(Hovered().Hotkey).IsEmpty();
        ControlBindings.Current.Reset(GameActions.ToggleRivals);

        TooltipContent Hovered()
        {
            button.EmitSignal(Control.SignalName.MouseEntered);
            tooltips.Tick(TooltipService.QuickDelaySeconds + 0.01f, new Vector2(700f, 400f));
            TooltipContent content = tooltips.ShownContent!;
            button.EmitSignal(Control.SignalName.MouseExited);
            return content;
        }
    }

    [TestCase]
    public async Task HideAllLeavesOnlyUrgentWarningsAndBringsEverythingBack()
    {
        NavSceneRoot nav = await Start();
        ArenaHudController hud = nav.Hud!;
        hud.Panels.Open(HudPanelTable.Rivals);

        Press(Key.F2);
        hud.ShowHqUnderAttackAlert();
        AssertThat(hud.HqAlertPanel.IsVisibleInTree()).IsTrue();
        foreach (Control hidden in new Control[] { hud.Rivals.Panel, hud.Market.Small.Panel, hud.Minimap, hud.BuildBar.Panel, hud.PauseButton })
        {
            AssertThat(hidden.IsVisibleInTree()).OverrideFailureMessage($"{hidden.Name} still shows.").IsFalse();
        }

        Press(Key.F2);
        AssertThat(hud.Rivals.Panel.IsVisibleInTree() && hud.Market.Small.Panel.IsVisibleInTree() && hud.BuildBar.Panel.IsVisibleInTree()).IsTrue();
        AssertThat(Settings.PanelIn("short_economy", HudPanelTable.Rivals.Id)!.Value.IsOpen).IsTrue();
    }

    [TestCase]
    public void WhatEarlierVersionsRememberedOfThePartsOfTheHudIsStillRead()
    {
        using (var old = new ConfigFile())
        {
            old.SetValue("panels", $"short_economy.{HudPart.Ticker}", "open pinned");
            old.SetValue("panels", $"watch_short_economy.{HudPart.SideLines}", "open minimised");
            old.Save(SettingsPath);
        }

        Settings.Reload();
        AssertThat(Settings.HudPartIn("short_economy", HudPart.Ticker)).IsEqual(HudPartState.Pinned);
        AssertThat(Settings.HudPartIn("watch_short_economy", HudPart.SideLines)).IsEqual(HudPartState.Minimised);

        Settings.SetHudPartIn("short_economy", HudPart.Ticker, HudPartState.Usual);
        Settings.Reload();
        AssertThat(Settings.HudPartIn("short_economy", HudPart.Ticker)).IsEqual(HudPartState.Usual);
        AssertThat(Settings.HudPartIn("watch_short_economy", HudPart.SideLines)).IsEqual(HudPartState.Minimised);
    }

    [TestCase]
    public async Task ADraggedPanelIsRememberedForItsModeUntilTheLayoutIsReset()
    {
        NavSceneRoot nav = await Start();
        HudPanel panel = nav.Hud!.Rivals.Panel;
        nav.Hud.Panels.Open(HudPanelTable.Rivals);
        await Frames();
        Vector2 home = panel.GlobalPosition;

        Drag(panel, new Vector2(-300f, 120f));
        AssertThat(panel.GlobalPosition).IsEqual(home + new Vector2(-300f, 120f));
        panel.PinButton.InvokeClick();
        panel.MinimiseButton.InvokeClick();
        PanelState left = Settings.PanelIn("short_economy", "rivals")!.Value;
        Settings.Reload();
        AssertThat(Settings.PanelIn("short_economy", "rivals")).IsEqual(left);
        AssertThat(left.IsOpen && left.IsMinimised && left.IsPinned).IsTrue();

        // The next match begins with it, and whoever watches one has a layout of their own.
        LeaveMatch(isReset: false);
        nav = await Start();
        panel = nav.Hud!.Rivals.Panel;
        AssertThat(panel.IsVisibleInTree()).IsTrue();
        AssertThat(panel.IsOpen).IsFalse();
        panel.MinimiseButton.InvokeClick();
        await Frames();
        AssertThat(panel.GlobalPosition).IsEqual(home + new Vector2(-300f, 120f));
        nav.Hud.Panels.UseLayout("short_economy", isWatching: true);
        AssertThat(panel.Visible).IsFalse();
        nav.Hud.Panels.UseLayout("short_economy", isWatching: false);
        AssertThat(panel.IsOpen).IsTrue();

        var settings = SettingsPanel.Ensure(_host!);
        settings.Open();
        settings.ShowTab(SettingsTab.Game);
        UiTestHelper.FindAllOfType<UiButton>(settings.PageOf(SettingsTab.Game)).Single(button => button.Text == "Reset the layout").InvokeClick();
        AssertThat(panel.Visible).IsFalse();
        AssertThat(Settings.HasPanelLayout).IsFalse();
        nav.Hud.Panels.Open(HudPanelTable.Rivals);
        await Frames();
        AssertThat(panel.GlobalPosition).IsEqual(home);
    }

    private async Task<NavSceneRoot> Start()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        nav.Hud!.Rivals.Refresh();
        await Frames();
        return nav;
    }

    private void LeaveMatch(bool isReset = true)
    {
        if (_host == null)
        {
            return;
        }

        string? kept = isReset ? null : Settings.PanelIn("short_economy", "rivals")?.ToText();
        UiTestHelper.CleanupUiSingletonsAndHost(_host);
        _host = null;
        if (kept != null && PanelState.TryParse(kept, out PanelState state))
        {
            Settings.SetPanelIn("short_economy", "rivals", state);
        }
    }

    private static void Drag(HudPanel panel, Vector2 way)
    {
        Vector2 at = panel.Header.GlobalPosition + new Vector2(12f, 8f);
        Root.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, inLocalCoords: true);
        Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at }, inLocalCoords: true);
        Root.PushInput(new InputEventMouseMotion { Position = at + way, GlobalPosition = at + way, ButtonMask = MouseButtonMask.Left }, inLocalCoords: true);
        Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at + way, GlobalPosition = at + way }, inLocalCoords: true);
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
