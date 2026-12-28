using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Player;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Settings;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Dialogs;

/// <summary>The Controls tab of the Settings screen: changing keys with the keyboard alone, asking before another action loses one, the search and own quick casts.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SettingsControlsTabTests
{
    private const string SettingsPath = "user://test_settings_controls_248.cfg";

    private IDisposable? _isolated;
    private Node3D? _host;
    private GameSettings _settings = null!;
    private SettingsPanel _panel = null!;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    private ControlBindings Bindings => _settings.Bindings;
    private SettingsPage Page => _panel.PageOf(SettingsTab.Controls);

    [BeforeTest]
    public void SetUp()
    {
        _isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        _settings = GameSettings.From(null)!;
        _host = new Node3D { Name = "SettingsControlsTestHost" };
        Root.AddChild(_host);
        _panel = SettingsPanel.Ensure(_host);
        _panel.Open();
        _panel.ShowTab(SettingsTab.Controls);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _isolated?.Dispose();
    }

    [TestCase]
    public void TheKeyboardAloneBindsAlsoTheKeysThatMoveTheFocus()
    {
        foreach (GameAction owner in new[] { GameActions.BuildingMode, GameActions.CenterCamera, GameActions.PanUp })
        {
            Bindings.Set(owner, []);
        }

        BindingRow row = RowOf(GameActions.Bid);
        row.Control.GrabFocus();
        foreach (Key key in new[] { Key.Tab, Key.Space, Key.Enter, Key.Up, Key.Alt })
        {
            Bindings.Set(GameActions.OtherOrderModifier, []);
            Tap(Key.Enter);
            AssertThat(_panel.BindingPrompt.IsOpen).IsTrue();

            // Held down, it repeats, and none of that may reach the row that has the keyboard again.
            Send(key, isPressed: true);
            Send(key, isPressed: true, isEcho: true);
            Send(key, isPressed: false);
            AssertThat(_panel.BindingPrompt.IsOpen).OverrideFailureMessage($"{key} is not taken").IsFalse();
            AssertThat(Bindings.Of(GameActions.Bid).Single() == key).OverrideFailureMessage($"{key} is not bound").IsTrue();
            AssertThat(row.KeyButtons[0].HasFocus()).OverrideFailureMessage($"{key} moves the focus").IsTrue();
        }

        Tap(Key.Right);
        Tap(Key.Enter);
        Tap(Key.F10);
        AssertThat(Bindings.Of(GameActions.Bid).Count).IsEqual(2);

        Tap(Key.Enter);
        Tap(Key.Escape);
        AssertThat(_panel.IsOpen && !_panel.BindingPrompt.IsOpen).IsTrue();
        AssertThat(Bindings.Of(GameActions.Bid).Count).IsEqual(2);

        // Away with the second key by itself, and with the whole row by its buttons.
        Tap(Key.Delete);
        AssertThat(Bindings.Of(GameActions.Bid).Single() == Key.Alt).IsTrue();
        row.ClearButton.GrabFocus();
        Tap(Key.Enter);
        AssertThat(Bindings.Of(GameActions.Bid).Count).IsEqual(0);
        AssertThat(row.AddButton.HasFocus()).IsTrue();
        row.ResetButton.GrabFocus();
        Tap(Key.Enter);
        AssertThat(Bindings.IsDefault(GameActions.Bid)).IsTrue();
    }

    [TestCase]
    public void NothingChangesUntilThePlayerDecidesWhoGetsATakenKey()
    {
        BindingRow row = RowOf(GameActions.Bid);
        void AskForTaken()
        {
            row.KeyButtons[0].InvokeClick();
            Tap(Key.H);
        }

        AskForTaken();
        AssertThat(_panel.BindingPrompt.DetailText).Contains(GameActions.SelectHero.Name);
        AssertThat(Bindings.IsDefault(GameActions.Bid) && Bindings.IsDefault(GameActions.SelectHero)).IsTrue();
        Tap(Key.Escape);
        AssertThat(_panel.IsOpen).IsTrue();
        AssertThat(Bindings.IsDefault(GameActions.Bid) && Bindings.IsDefault(GameActions.SelectHero)).IsTrue();

        AskForTaken();
        Tap(Key.Enter);
        AssertThat(Bindings.Of(GameActions.Bid).Single() == Key.H).IsTrue();
        AssertThat(Bindings.Of(GameActions.SelectHero).Count).IsEqual(0);

        // Its default is in use by now, so going back asks too.
        RowOf(GameActions.SelectHero).ResetButton.InvokeClick();
        AssertThat(_panel.BindingPrompt.DetailText).Contains(GameActions.Bid.Name);
        AssertThat(Bindings.Of(GameActions.SelectHero).Count).IsEqual(0);
        _panel.BindingPrompt.TakeButton.InvokeClick();
        AssertThat(Bindings.IsDefault(GameActions.SelectHero)).IsTrue();
        AssertThat(Bindings.Of(GameActions.Bid).Count).IsEqual(0);
    }

    [TestCase]
    public async Task WhatCannotBeBoundIsRefusedWithAReason()
    {
        foreach ((GameAction action, MouseButton button) in new[] { (GameActions.Bid, MouseButton.Right), (GameActions.ShowFlow, MouseButton.WheelLeft) })
        {
            RowOf(action).KeyButtons[0].InvokeClick();
            Click(button, Vector2.Zero);
            AssertThat(_panel.BindingPrompt.IsOpen).IsTrue();
            AssertThat(_panel.BindingPrompt.ReasonText).IsNotEmpty();
            Tap(Key.Escape);
            AssertThat(Bindings.IsDefault(action)).IsTrue();
        }

        // The left button is refused as well, but still clicks on Cancel.
        RowOf(GameActions.Bid).KeyButtons[0].InvokeClick();
        await _panel.ToSignal(_panel.GetTree(), SceneTree.SignalName.ProcessFrame);
        Click(MouseButton.Left, Vector2.Zero);
        AssertThat(_panel.BindingPrompt.ReasonText).IsNotEmpty();
        Click(MouseButton.Left, _panel.BindingPrompt.CancelButton.GetGlobalRect().GetCenter());
        AssertThat(_panel.BindingPrompt.IsOpen).IsFalse();
        AssertThat(_panel.IsOpen && Bindings.IsDefault(GameActions.Bid)).IsTrue();
    }

    [TestCase]
    public void TheSearchFindsActionsByNameAndByKey()
    {
        Search("combat ability");
        AssertThat(Found()).IsEqual($"{GameActions.HeroFirstCombat.Name}, {GameActions.HeroSecondCombat.Name}");

        // One letter is a key, whoever has it by now.
        Bindings.Set(GameActions.Bid, [Key.O], takesFromOthers: true);
        Search("o");
        AssertThat(Found()).IsEqual(GameActions.Bid.Name);

        Search("no such thing");
        AssertThat(Found()).IsEmpty();
        Search("bid");
        Tap(Key.Down);
        AssertThat(RowOf(GameActions.Bid).KeyButtons[0].HasFocus()).IsTrue();
        Tap(Key.Up);
        AssertThat(_panel.SearchField.IsEditing()).IsTrue();
        Tap(Key.Escape);
        AssertThat(_panel.IsOpen).IsTrue();
        AssertThat(Page.ShownLines.OfType<BindingRow>().Count()).IsEqual(GameActions.All.Count);
    }

    [TestCase]
    public void AHeroCanCastInItsOwnWayUntilTheTabGoesBackToItsDefaults()
    {
        QuickCastHero hero = QuickCastSettings.HeroesOf(UnitCatalog.Default)[0];
        SettingRow single = _panel.RowsOf(SettingsTab.Controls).Single(row => row.FoldButton.Visible);
        single.FoldButton.InvokeClick();
        SettingRow ofHero = _panel.RowsOf(SettingsTab.Controls).First(row => row.LabelText == hero.Hero.DisplayName);
        AssertThat(ofHero.Choice.Text).Contains("Off");
        _settings.QuickCasts.General.Value = QuickCast.OnRelease;
        AssertThat(ofHero.Choice.Text).Contains("On release");

        ofHero.Choice.Select(2);
        ofHero.Choice.EmitSignal(OptionButton.SignalName.ItemSelected, 2);
        AssertThat(_settings.QuickCasts.For(hero.Hero, hero.Slots[0])).IsEqual(QuickCast.OnPress);

        // One button for all of them, which leaves the keyboard on the row.
        single.Action.GrabFocus();
        Tap(Key.Enter);
        AssertThat(_settings.QuickCasts.HasOwn).IsFalse();
        AssertThat(single.FoldButton.HasFocus()).IsTrue();

        _settings.QuickCasts.SetOwn(hero.Hero, hero.Slots[0], QuickCast.OnPress);
        _settings.PanSpeed.Value = 2f;
        Bindings.Set(GameActions.Bid, []);
        _panel.ResetTabButton.InvokeClick();
        AssertThat(_settings.QuickCasts.HasOwn).IsFalse();
        AssertThat(_settings.QuickCasts.General.IsDefault && _settings.PanSpeed.IsDefault && Bindings.IsDefault(GameActions.Bid)).IsTrue();
        AssertThat(_panel.ResetTabButton.Interactable).IsFalse();
    }

    private BindingRow RowOf(GameAction action) => Page.Lines.OfType<BindingRow>().Single(row => row.Action == action);

    private string Found() => string.Join(", ", Page.ShownLines.Select(line => line.LabelText));

    private void Search(string text)
    {
        _panel.SearchField.GrabFocus();
        _panel.SearchField.Text = text;
        _panel.SearchField.EmitSignal(LineEdit.SignalName.TextChanged, text);
    }

    private static void Click(MouseButton button, Vector2 at)
    {
        foreach (bool isPressed in new[] { true, false })
        {
            Root.PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = isPressed, Position = at, GlobalPosition = at }, inLocalCoords: true);
        }
    }

    private static void Tap(Key key)
    {
        Send(key, isPressed: true);
        Send(key, isPressed: false);
    }

    private static void Send(Key key, bool isPressed, bool isEcho = false) =>
        Root.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = isPressed, Echo = isEcho });
}
