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
    [Export] private SettingsPage[] _pages = [];
    /// <summary>For the Controls tab, which is far longer than the others.</summary>
    [Export] private Control _searchRow = null!;
    [Export] private LineEdit _search = null!;
    [Export] private Label _nothingFound = null!;
    [Export] private UiButton _resetTabButton = null!;
    [Export] private UiButton _doneButton = null!;
    [Export] private KeepWindowPrompt _keepPrompt = null!;
    [Export] private BindingPrompt _bindingPrompt = null!;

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
    public BindingPrompt BindingPrompt => _bindingPrompt;
    public LineEdit SearchField => _search;

    /// <summary>Returns the scene's panel, instancing settings_panel.tscn under <paramref name="parent"/> the first time.</summary>
    public static SettingsPanel Ensure(Node parent) => UiGroups.Ensure<SettingsPanel>(parent, UiGroups.SettingsPanel, ScenePath);

    public UiButton TabButton(SettingsTab tab) => _tabButtons[(int)tab];

    /// <summary>The page of <paramref name="tab"/>, with its rows.</summary>
    public SettingsPage PageOf(SettingsTab tab)
    {
        SettingsPage page = _pages[(int)tab];
        if (!page.IsFilled && _settings != null)
        {
            page.Fill(SettingsRows.Of(tab, _settings), Change, _bindingPrompt);
            page.Arranged += LinkFocus;
        }

        return page;
    }

    /// <summary>The rows of <paramref name="tab"/> that set something with a control of their own, from top to bottom.</summary>
    public IReadOnlyList<SettingRow> RowsOf(SettingsTab tab) => [.. PageOf(tab).Lines.OfType<SettingRow>()];

    /// <summary>The row that sets <paramref name="setting"/>.</summary>
    public SettingRow RowOf(GameSetting setting) => Enum.GetValues<SettingsTab>().SelectMany(RowsOf).First(row => row.Setting == setting);

    public override void _EnterTree()
    {
        _joined = UiGroups.JoinAsOnly(this, UiGroups.SettingsPanel);
        if (_joined && GameSettings.From(this) is GameSettings settings)
        {
            _settings = settings;
            _settings.Changed += Refresh;
            _settings.Bindings.Changed += Refresh;
        }
    }

    public override void _Ready()
    {
        GetViewport().GuiFocusChanged += ScrollToRow;
        _keepPrompt.Answered += EndTrial;
        _bindingPrompt.Opened += () => LetKeyboardIn(false);
        _bindingPrompt.Closed += (row, place) =>
        {
            LetKeyboardIn(true);
            row.TakeFocus(place);
        };
        foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
        {
            TabButton(tab).Pressed += () => ShowTab(tab, withSound: true);
        }

        FitCardToScreen();
        ShowTab(SettingsTab.Video);
    }

    public override void _ExitTree()
    {
        if (IsNodeReady())
        {
            GetViewport().GuiFocusChanged -= ScrollToRow;
        }

        if (_settings != null)
        {
            _settings.Changed -= Refresh;
            _settings.Bindings.Changed -= Refresh;
            _settings.EndTrial(keepsWindow: false);
            _settings = null;
        }
    }

    /// <summary>The arrows beside each other in the tabs go to the next one, and long pages have keys of their own.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || _keepPrompt.IsOpen || _bindingPrompt.IsOpen || ControlsOverlay.IsOpenIn(this))
        {
            return;
        }

        if (HandlePageKey(@event))
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (!TabButton(Tab).HasFocus())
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

    /// <summary>What Esc does: puts a changed window back, leaves a key as it is, or closes the screen.</summary>
    public void GoBack()
    {
        if (_keepPrompt.IsOpen)
        {
            _keepPrompt.Answer(false);
        }
        else if (_bindingPrompt.IsOpen)
        {
            _bindingPrompt.Cancel();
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
        PageOf(tab);
        _searchRow.Visible = tab == SettingsTab.Controls;
        SearchFor(string.Empty);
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
            SearchFor(string.Empty);
            Refresh();
        }
        else
        {
            _keepPrompt.Answer(false);
            _bindingPrompt.Cancel();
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
            LetKeyboardIn(false);
            _keepPrompt.Open();
        }
        else
        {
            _settings.EndTrial(keepsWindow: true);
        }
    }

    /// <summary>Takes the keyboard from everything under a question, or gives it back.</summary>
    private void LetKeyboardIn(bool isFree) =>
        _center.FocusBehaviorRecursive = isFree ? Control.FocusBehaviorRecursiveEnum.Inherited : Control.FocusBehaviorRecursiveEnum.Disabled;

    /// <summary>Page up and down on a long page, and what leaves the search. False for anything else.</summary>
    private bool HandlePageKey(InputEvent input)
    {
        int turn = input.IsActionPressed("ui_page_down", allowEcho: true) ? 1 : input.IsActionPressed("ui_page_up", allowEcho: true) ? -1 : 0;
        if (turn != 0)
        {
            return PageOf(Tab).TurnPage(turn);
        }

        if (!_search.HasFocus())
        {
            return false;
        }

        // The field would keep all of these to itself while the player types.
        if (input.IsActionPressed("ui_down") || input.IsActionPressed("ui_text_submit"))
        {
            _search.FindValidFocusNeighbor(Side.Bottom)?.GrabFocus();
        }
        else if (input.IsActionPressed("ui_up"))
        {
            TabButton(Tab).GrabFocus();
        }
        else if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            return false;
        }
        else if (_search.Text.Length > 0)
        {
            SearchFor(string.Empty);
        }
        else
        {
            Close();
        }

        return true;
    }

    private void SearchFor(string text)
    {
        if (_search.Text != text)
        {
            _search.Text = text;
        }

        SettingsPage page = PageOf(Tab);
        if (page.Search != text)
        {
            page.Search = text;
        }

        _nothingFound.Visible = page.IsEmpty;
    }

    private void EndTrial(bool keeps)
    {
        LetKeyboardIn(true);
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

        SettingsPage page = PageOf(Tab);
        page.Refresh();
        _resetTabButton.Interactable = !page.IsDefault;
        _resetTabButton.FocusMode = _resetTabButton.Interactable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;
        LinkFocus();
    }

    /// <summary>Leads the arrows from the tabs through the rows to the buttons below, and never out of the screen to what lies behind it.</summary>
    private void LinkFocus()
    {
        Control above = TabButton(Tab);
        Stay(above, Side.Top);
        if (_searchRow.Visible)
        {
            SettingsPage.Lead(above, Side.Bottom, _search);
            SettingsPage.Lead(_search, Side.Top, above);
            above = _search;
        }

        Control last = PageOf(Tab).LinkFocus(above, _doneButton);
        SettingsPage.Lead(_resetTabButton, Side.Top, last);
        SettingsPage.Lead(_resetTabButton, Side.Right, _doneButton);
        SettingsPage.Lead(_doneButton, Side.Left, _resetTabButton.Interactable ? _resetTabButton : _doneButton);
        Stay(_doneButton, Side.Right);
        Stay(_doneButton, Side.Bottom);
        Stay(_resetTabButton, Side.Left);
        Stay(_resetTabButton, Side.Bottom);
    }

    /// <summary>Brings the whole row that has the keyboard into view, where the container by itself would only show the button.</summary>
    private void ScrollToRow(Control focused)
    {
        if (PageOf(Tab).RowWith(focused) is SettingsLine row)
        {
            _scroll.EnsureControlVisible(row);
        }
    }

    private static void Stay(Control control, Side side) => SettingsPage.Lead(control, side, control);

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
        Change(PageOf(Tab).Reset);
        if (!_keepPrompt.IsOpen)
        {
            _doneButton.GrabFocus();
        }
    }

    /// <summary>Whoever comes by keyboard types at once.</summary>
    private void OnSearchFocused() => _search.Edit();

    private void OnSearchChanged(string text)
    {
        SearchFor(text);
        _scroll.ScrollVertical = 0;
    }
}
