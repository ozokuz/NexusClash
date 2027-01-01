using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Dialogs;

/// <summary>The Settings screen over an own settings file: its rows, its tabs, the keyboard and the question about a new window.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SettingsPanelTests
{
    private const string SettingsPath = "user://test_settings_panel_248.cfg";

    private IDisposable? _isolated;
    private Node3D? _host;
    private GameSettings _settings = null!;
    private SettingsPanel _panel = null!;
    private float _seconds;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    [BeforeTest]
    public void SetUp()
    {
        _isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        _settings = GameSettings.From(null)!;
        _host = new Node3D { Name = "SettingsPanelTestHost" };
        Root.AddChild(_host);
        _panel = SettingsPanel.Ensure(_host);
        _seconds = 0f;
        _panel.KeepPrompt.Clock = () => _seconds;
        _panel.Open();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        _isolated?.Dispose();
    }

    [TestCase]
    public void EveryRowSetsSomethingThatSurvivesARestartAndGoesBackToItsDefault()
    {
        SettingRow[] rows = [.. Enum.GetValues<SettingsTab>().SelectMany(_panel.RowsOf).Where(row => row.Setting != null)];
        AssertThat(rows.All(row => row.Setting!.IsDefault)).OverrideFailureMessage("Opening the screen changed something").IsTrue();
        foreach (SettingRow row in rows)
        {
            // The resolution waits for a window.
            _settings.WindowMode.Value = row.Setting == _settings.Resolution ? GameWindowMode.Windowed : _settings.WindowMode.Default;
            AssertThat(row.IsEnabled).OverrideFailureMessage(row.LabelText).IsTrue();

            Use(row);
            _panel.KeepPrompt.Answer(true);
            AssertThat(row.Setting!.IsDefault).OverrideFailureMessage($"{row.LabelText} changes nothing").IsFalse();
            _settings.Reload();
            AssertThat(row.Setting.IsDefault).OverrideFailureMessage($"{row.LabelText} is not saved").IsFalse();

            row.ResetButton.InvokeClick();
            _panel.KeepPrompt.Answer(true);
            AssertThat(row.Setting.IsDefault).OverrideFailureMessage($"{row.LabelText} has no way back").IsTrue();
        }
    }

    [TestCase]
    public void PickingALookChangesTheUiAtOnceAndKeepsTheScreenOpen()
    {
        _panel.TabButton(SettingsTab.Game).InvokeClick();
        LookRow row = _panel.FindChildren("*", owned: false).OfType<LookRow>().Single();
        LookSample other = row.Samples.First(sample => sample.LookName != _settings.Look.Default);

        other.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(UiLook.Shown.ResourcePath.GetFile().GetBaseName()).IsEqual(other.LookName);
        AssertThat(UiTheme.Resource.GetColor("font_color", "Button")).IsEqual(UiLook.Named(other.LookName).Colour("on_button"));
        AssertThat(_panel.IsOpen).IsTrue();
        _settings.Reload();
        AssertThat(_settings.Look.Value).IsEqual(other.LookName);

        // A look that is no longer there.
        using (var file = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Write))
        {
            file.StoreString("[settings]\n\nlook=\"chrome\"\n");
        }

        _settings.Reload();
        AssertThat(_settings.Look.Value).IsEqual(UiLook.Names[0]);
    }

    [TestCase]
    public void ATabGoesBackToItsDefaultsAndLeavesTheOthers()
    {
        _settings.Vsync.Value = false;
        _settings.FpsLimit.Value = 60;
        _settings.MasterVolume.Value = 0.3f;

        _panel.ResetTabButton.InvokeClick();

        AssertThat(_panel.RowsOf(SettingsTab.Video).All(row => row.Setting!.IsDefault)).IsTrue();
        AssertThat(_settings.MasterVolume.Percent).IsEqual(30);
    }

    [TestCase]
    public void TheKeyboardAloneReachesEverythingAndNeverLeavesTheScreen()
    {
        AssertThat(_panel.TabButton(SettingsTab.Video).HasFocus()).IsTrue();
        Press(Key.Right);
        AssertThat(_panel.Tab).IsEqual(SettingsTab.Audio);
        AssertThat(_panel.TabButton(SettingsTab.Audio).HasFocus()).IsTrue();

        foreach (SettingRow row in _panel.RowsOf(SettingsTab.Audio))
        {
            Press(Key.Down);
            AssertThat(row.Control.HasFocus()).OverrideFailureMessage(row.LabelText).IsTrue();
        }

        Press(Key.Space);
        AssertThat(_settings.MuteInBackground.Value).IsTrue();
        Press(Key.Right);
        AssertThat(_panel.RowOf(_settings.MuteInBackground).ResetButton.HasFocus()).IsTrue();
        Press(Key.Space);
        AssertThat(_settings.MuteInBackground.Value).IsFalse();
        AssertThat(_panel.RowOf(_settings.MuteInBackground).Control.HasFocus()).IsTrue();

        foreach (Key key in new[] { Key.Left, Key.Down, Key.Right, Key.Down, Key.Down, Key.Tab, Key.Tab, Key.Tab })
        {
            Press(key);
            AssertThat(Root.GuiGetFocusOwner() is Control focused && _panel.IsAncestorOf(focused)).OverrideFailureMessage(key.ToString()).IsTrue();
        }

        Press(Key.Escape);
        AssertThat(_panel.IsOpen).IsFalse();
    }

    [TestCase]
    public void ANewWindowGoesBackUnlessThePlayerKeepsIt()
    {
        SettingRow mode = _panel.RowOf(_settings.WindowMode);
        GameSettings restarted = new();
        try
        {
            restarted.UseSettingsPath(SettingsPath);
            Pick(mode, (int)GameWindowMode.Windowed);
            AssertThat(_settings.WindowMode.Value).IsEqual(GameWindowMode.Windowed);
            AssertThat(_panel.KeepPrompt.IsOpen).IsTrue();
            // A game that is killed because nothing shows comes back as it was.
            AssertThat(restarted.WindowMode.Value).IsEqual(_settings.WindowMode.Default);

            _seconds = KeepWindowPrompt.Seconds + 1f;
            _panel.KeepPrompt._Process(0.0);
            AssertThat(_panel.KeepPrompt.IsOpen).IsFalse();
            AssertThat(_settings.WindowMode.Value).IsEqual(_settings.WindowMode.Default);

            Pick(mode, (int)GameWindowMode.Exclusive);
            Press(Key.Escape);
            AssertThat(_panel.IsOpen).IsTrue();
            AssertThat(_settings.WindowMode.Value).IsEqual(_settings.WindowMode.Default);

            Pick(mode, (int)GameWindowMode.Exclusive);
            _panel.KeepPrompt.KeepButton.InvokeClick();
            restarted.Reload();
            AssertThat(restarted.WindowMode.Value).IsEqual(GameWindowMode.Exclusive);
        }
        finally
        {
            restarted.Free();
        }
    }

    [TestCase]
    public async System.Threading.Tasks.Task TheScreenHasOneSizeForEveryTabAndFitsAtTheLargestUiScale()
    {
        foreach (float scale in new[] { 1f, _settings.UiScale.Max })
        {
            _settings.UiScale.Value = scale;
            Rect2? size = null;
            foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
            {
                _panel.ShowTab(tab);
                await _panel.ToSignal(_panel.GetTree(), SceneTree.SignalName.ProcessFrame);
                await _panel.ToSignal(_panel.GetTree(), SceneTree.SignalName.ProcessFrame);
                Rect2 card = _panel.Card.GetGlobalRect();
                size ??= card;
                AssertThat(card).IsEqual(size.Value);
                AssertThat(Root.GetVisibleRect().Encloses(card)).OverrideFailureMessage($"{card} in {Root.GetVisibleRect()}").IsTrue();
            }
        }
    }

    /// <summary>Changes what the row sets by its own control.</summary>
    /// <summary>The button of a dropdown is drawn pressed in, with its arrow up, for as long as its list is open.</summary>
    [TestCase]
    public void ADropdownStaysPressedInWhileItsListIsOpen()
    {
        OptionButton choice = _panel.RowsOf(SettingsTab.Video).First(row => row.Control == row.Choice).Choice;
        choice.GrabFocus();
        Press(Key.Enter);
        AssertThat(choice.GetPopup().Visible).IsTrue();
        AssertThat(choice.GetDrawMode()).IsEqual(BaseButton.DrawMode.Pressed);

        choice.GetPopup().Hide();
        AssertThat(choice.GetDrawMode()).IsNotEqual(BaseButton.DrawMode.Pressed);
    }

    private static void Use(SettingRow row)
    {
        if (row.Control == row.Slider)
        {
            row.Slider.Value = row.Slider.Value > row.Slider.MinValue ? row.Slider.MinValue : row.Slider.MaxValue;
        }
        else if (row.Control == row.Choice)
        {
            Pick(row, (row.Choice.Selected + 1) % row.Choice.ItemCount);
        }
        else
        {
            row.Switch.InvokeClick();
        }
    }

    private static void Pick(SettingRow row, int option)
    {
        row.Choice.Select(option);
        row.Choice.EmitSignal(OptionButton.SignalName.ItemSelected, option);
    }

    private static void Press(Key key)
    {
        foreach (bool isPressed in new[] { true, false })
        {
            Root.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = isPressed });
        }
    }
}
