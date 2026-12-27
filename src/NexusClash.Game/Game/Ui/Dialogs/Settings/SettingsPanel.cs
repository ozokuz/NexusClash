using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// The Settings screen, opened from the title screen and the pause menu. Its frame is authored in settings_panel.tscn, with a page for each
/// <see cref="SettingsTab"/>; the rows on them come from <see cref="SettingsRows"/>. Changes apply and save at once via GameSettings, but one of the
/// window is only saved once the player keeps it.
/// </summary>
public sealed partial class SettingsPanel : CanvasLayer
{
    public const int SortingOrder = 55;
    public const string ScenePath = "res://Game/Ui/Dialogs/Settings/settings_panel.tscn";
    private const float ScreenMargin = 14f;
    private static readonly Vector2 _cardSize = new(760f, 600f);

    /// <summary>The panel living in <paramref name="context"/>'s tree, if one was opened there.</summary>
    public static SettingsPanel? Find(Node? context) => UiGroups.First<SettingsPanel>(context, UiGroups.SettingsPanel);

    public static bool IsOpenIn(Node? context) => Find(context)?.IsOpen == true;

    public new event Action<bool> VisibilityChanged = null!;

    [Export] private Control _screenRoot = null!;
    /// <summary>Everything but the question over it.</summary>
    [Export] private Control _center = null!;
    [Export] private UiPanel _card = null!;
    [Export] private ScrollContainer _scroll = null!;
    /// <summary>In the order of <see cref="SettingsTab"/>, as the pages are.</summary>
    [Export] private UiButton[] _tabButtons = [];
    [Export] private VBoxContainer[] _pages = [];
    [Export] private UiButton _resetTabButton = null!;
    [Export] private UiButton _doneButton = null!;
    [Export] private KeepWindowPrompt _keepPrompt = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly Dictionary<SettingsTab, List<SettingRow>> _rows = [];
    private GameSettings? _settings;
    private Control? _focusBefore;
    private bool _isOpen;
    private bool _joined;

    public bool IsOpen => _isOpen;
    public int SortingLayer => Layer;
    public UiPanel Card => _card;
    public ScrollContainer Scroll => _scroll;
    public SettingsTab Tab { get; private set; }
    public UiButton ResetTabButton => _resetTabButton;
    public UiButton DoneButton => _doneButton;
    public KeepWindowPrompt KeepPrompt => _keepPrompt;

    /// <summary>Returns the scene's panel, instancing settings_panel.tscn under <paramref name="parent"/> the first time.</summary>
    public static SettingsPanel Ensure(Node parent) => UiGroups.Ensure<SettingsPanel>(parent, UiGroups.SettingsPanel, ScenePath);

    public UiButton TabButton(SettingsTab tab) => _tabButtons[(int)tab];

    /// <summary>The rows of <paramref name="tab"/> from top to bottom.</summary>
    public IReadOnlyList<SettingRow> RowsOf(SettingsTab tab) => _rows[tab];

    /// <summary>The row that sets <paramref name="setting"/>.</summary>
    public SettingRow RowOf(GameSetting setting) => _rows.Values.SelectMany(rows => rows).First(row => row.Setting == setting);

    public override void _EnterTree()
    {
        _joined = UiGroups.JoinAsOnly(this, UiGroups.SettingsPanel);
        if (_joined && GameSettings.From(this) is GameSettings settings)
        {
            _settings = settings;
            _settings.Changed += Refresh;
        }
    }

    public override void _Ready()
    {
        _keepPrompt.Answered += EndTrial;
        foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
        {
            _rows[tab] = [];
            foreach (SettingRowDefinition definition in _settings == null ? [] : SettingsRows.Of(tab, _settings))
            {
                SettingRow row = _rowScene.Instantiate<SettingRow>();
                row.Name = definition.Label.Replace(" ", string.Empty, StringComparison.Ordinal);
                _pages[(int)tab].AddChild(row);
                row.Bind(definition, Change);
                _rows[tab].Add(row);
            }

            TabButton(tab).Pressed += () => ShowTab(tab, withSound: true);
        }

        FitCardToScreen();
        ShowTab(SettingsTab.Video);
    }

    public override void _ExitTree()
    {
        if (_settings != null)
        {
            _settings.Changed -= Refresh;
            _settings.EndTrial(keepsWindow: false);
            _settings = null;
        }
    }

    /// <summary>The arrows beside each other in the tabs go to the next one.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || _keepPrompt.IsOpen || !TabButton(Tab).HasFocus())
        {
            return;
        }

        int step = @event.IsActionPressed("ui_right", allowEcho: true) ? 1 : @event.IsActionPressed("ui_left", allowEcho: true) ? -1 : 0;
        if (step == 0)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        SettingsTab[] shown = [.. Enum.GetValues<SettingsTab>().Where(tab => TabButton(tab).Visible)];
        int next = Array.IndexOf(shown, Tab) + step;
        if (next >= 0 && next < shown.Length)
        {
            ShowTab(shown[next], withSound: true);
            TabButton(Tab).GrabFocus();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_isOpen || MatchFlowController.Find(this) != null)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            if (ControlsOverlay.IsOpenOrJustClosedIn(this))
            {
                return;
            }

            GoBack();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    /// <summary>What Esc does: puts a changed window back, or closes the screen.</summary>
    public void GoBack()
    {
        if (_keepPrompt.IsOpen)
        {
            _keepPrompt.Answer(false);
        }
        else
        {
            Close();
        }
    }

    public void ShowTab(SettingsTab tab, bool withSound = false)
    {
        if (withSound && tab != Tab)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        }

        Tab = tab;
        for (int i = 0; i < _pages.Length; i++)
        {
            bool isShown = i == (int)tab;
            _pages[i].Visible = isShown;
            _tabButtons[i].ThemeTypeVariation = isShown ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            _tabButtons[i].Label.ThemeTypeVariation = (isShown ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
            // The keyboard comes back to the tab that is shown, whichever way it comes.
            _tabButtons[i].FocusMode = isShown ? Control.FocusModeEnum.All : Control.FocusModeEnum.Click;
        }

        _scroll.ScrollVertical = 0;
        _resetTabButton.Text = $"Reset {tab}";
        Refresh();
    }

    private void SetOpen(bool open)
    {
        if (_isOpen == open)
        {
            return;
        }

        _isOpen = open;
        if (open)
        {
            _focusBefore = GetViewport()?.GuiGetFocusOwner();
            Refresh();
        }
        else
        {
            _keepPrompt.Answer(false);
        }

        _screenRoot.Visible = open;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        VisibilityChanged?.Invoke(open);
        if (open)
        {
            TabButton(Tab).GrabFocus();
        }
        else if (GetViewport()?.GuiGetFocusOwner() == null
            && _focusBefore != null && IsInstanceValid(_focusBefore) && _focusBefore.IsVisibleInTree())
        {
            _focusBefore.GrabFocus();
        }
    }

    /// <summary>Runs a change the player makes, and asks whether to keep it if it changed the window.</summary>
    private void Change(Action change)
    {
        _settings!.BeginTrial();
        change();
        if (_settings.IsWindowTried)
        {
            _center.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
            _keepPrompt.Open();
        }
        else
        {
            _settings.EndTrial(keepsWindow: true);
        }
    }

    private void EndTrial(bool keeps)
    {
        _center.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Inherited;
        _settings?.EndTrial(keeps);
        Refresh();
        if (_isOpen)
        {
            RowOf(_settings!.WindowMode).Control.GrabFocus();
        }
    }

    private void Refresh()
    {
        if (!IsNodeReady() || _settings == null)
        {
            return;
        }

        foreach (SettingRow row in _rows.Values.SelectMany(rows => rows))
        {
            row.Refresh();
        }

        _resetTabButton.Interactable = _rows[Tab].Any(row => row.Setting is { IsDefault: false });
        _resetTabButton.FocusMode = _resetTabButton.Interactable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;
        LinkFocus();
    }

    /// <summary>Leads the arrows from the tabs through the rows to the buttons below, and never out of the screen to what lies behind it.</summary>
    private void LinkFocus()
    {
        Control above = TabButton(Tab);
        Stay(above, Side.Top);
        foreach (SettingRow row in _rows[Tab].Where(row => row.IsEnabled))
        {
            Link(above, row.Control);
            Stay(row.Control, Side.Left);
            row.Control.FocusNeighborRight = row.Control.GetPathTo(row.ResetButton.Visible ? row.ResetButton : row.Control);
            row.ResetButton.FocusNeighborLeft = row.ResetButton.GetPathTo(row.Control);
            row.ResetButton.FocusNeighborTop = row.ResetButton.GetPathTo(above);
            Stay(row.ResetButton, Side.Right);
            above = row.Control;
        }

        Link(above, _doneButton);
        _resetTabButton.FocusNeighborTop = _resetTabButton.GetPathTo(above);
        _resetTabButton.FocusNeighborRight = _resetTabButton.GetPathTo(_doneButton);
        _doneButton.FocusNeighborLeft = _doneButton.GetPathTo(_resetTabButton.Interactable ? _resetTabButton : _doneButton);
        Stay(_doneButton, Side.Right);
        Stay(_doneButton, Side.Bottom);
        Stay(_resetTabButton, Side.Left);
        Stay(_resetTabButton, Side.Bottom);
    }

    private static void Link(Control above, Control below)
    {
        above.FocusNeighborBottom = above.GetPathTo(below);
        below.FocusNeighborTop = below.GetPathTo(above);
    }

    private static void Stay(Control control, Side side) => control.SetFocusNeighbor(side, control.GetPathTo(control));

    /// <summary>The same size for every tab, or what the screen leaves. Connected to the screen's resizes.</summary>
    private void FitCardToScreen()
    {
        if (_card != null)
        {
            _card.CustomMinimumSize = _cardSize.Min(_screenRoot.Size - (Vector2.One * ScreenMargin * 2f));
        }
    }

    // Connected in settings_panel.tscn.
    private void OnBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            Close();
        }
    }

    private void OnResetTabPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Change(() =>
        {
            foreach (SettingRow row in _rows[Tab])
            {
                row.Setting?.Reset();
            }
        });
        if (!_keepPrompt.IsOpen)
        {
            _doneButton.GrabFocus();
        }
    }
}
