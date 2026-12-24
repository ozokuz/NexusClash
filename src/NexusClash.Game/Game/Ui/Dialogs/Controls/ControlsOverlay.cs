using System;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.Controls;

/// <summary>
/// The Controls overlay: a rounded card listing every key. The card is authored in
/// controls_overlay.tscn; its rows are instanced from controls_entry_row.tscn for each entry in
/// ControlBindings.Sections, so a rebound key shows here. F1 toggles it; Esc closes it.
/// Entries that do not fit the screen scroll between the title and the Close button.
/// Freezes time when opened over a running solo match.
/// </summary>
public sealed partial class ControlsOverlay : CanvasLayer
{
    public const int SortingOrder = 60;
    public const string ScenePath = "res://Game/Ui/Dialogs/Controls/controls_overlay.tscn";
    private const int LeftColumnSections = 2;
    private const float CardWidth = 864f;
    private const float ScreenMargin = 14f;

    /// <summary>The overlay living in <paramref name="context"/>'s tree, if one was opened there.</summary>
    public static ControlsOverlay? Find(Node? context) => UiGroups.First<ControlsOverlay>(context, UiGroups.ControlsOverlay);

    public static bool IsOpenIn(Node? context) => Find(context)?.IsOpen == true;

    /// <summary>True when the overlay in <paramref name="context"/>'s tree is open or closed on this frame's Escape.</summary>
    public static bool IsOpenOrJustClosedIn(Node? context) =>
        Find(context) is ControlsOverlay overlay && (overlay.IsOpen || overlay.ClosedThisFrame);

    public new event Action<bool> VisibilityChanged = null!;

    [Export] private Control _screenRoot = null!;
    [Export] private UiPanel _card = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private Control _columns = null!;
    [Export] private VBoxContainer _leftColumn = null!;
    [Export] private VBoxContainer _rightColumn = null!;
    [Export] private UiButton _closeButton = null!;
    [Export] private PackedScene _sectionHeaderScene = null!;
    [Export] private PackedScene _entryRowScene = null!;
    private bool _isOpen;
    private ulong _lastClosedFrame;

    public bool IsOpen => _isOpen;
    public ulong LastClosedFrame => _lastClosedFrame;
    public bool ClosedThisFrame => _lastClosedFrame == Engine.GetProcessFrames();
    public int SortingLayer => Layer;
    public UiPanel Card => _card;
    public ScrollContainer Scroll => _scroll;
    public UiButton CloseButton => _closeButton;

    /// <summary>Returns the scene's overlay, instancing controls_overlay.tscn under <paramref name="parent"/> the first time.</summary>
    public static ControlsOverlay Ensure(Node parent) => UiGroups.Ensure<ControlsOverlay>(parent, UiGroups.ControlsOverlay, ScenePath);

    public override void _EnterTree()
    {
        UiGroups.JoinAsOnly(this, UiGroups.ControlsOverlay);
    }

    public override void _Ready()
    {
        for (int i = 0; i < ControlBindings.Sections.Count; i++)
        {
            AddSection(i < LeftColumnSections ? _leftColumn : _rightColumn, ControlBindings.Sections[i]);
        }

        FitCardToScreen();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == ControlBindings.ToggleControls)
            {
                if (HandleToggleKey())
                {
                    GetViewport()?.SetInputAsHandled();
                }
            }
            else if (_isOpen && MatchFlowController.Find(this) == null && key.Keycode == Key.Escape)
            {
                Close();
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    public bool HandleToggleKey()
    {
        var flow = MatchFlowController.Find(this);
        if (!_isOpen && flow != null
            && (flow.CurrentScreen == MatchFlowScreen.Victory
                || flow.CurrentScreen == MatchFlowScreen.Defeat
                || flow.CurrentScreen == MatchFlowScreen.Interrupted))
        {
            return false;
        }

        Toggle();
        return true;
    }

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);
    public void Toggle() => SetOpen(!_isOpen);

    private void SetOpen(bool open)
    {
        if (_isOpen == open)
        {
            return;
        }

        _isOpen = open;
        if (!open)
        {
            _lastClosedFrame = Engine.GetProcessFrames();
        }

        _screenRoot.Visible = open;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        MatchFlowController.Find(this)?.HandleControlsOverlayChanged(open);
        VisibilityChanged?.Invoke(open);
    }

    /// <summary>Gives the entries the height they need, or what the screen leaves them. Connected to the screen's resizes and the entries' size.</summary>
    private void FitCardToScreen()
    {
        if (!IsNodeReady())
        {
            return;
        }

        Vector2 room = _screenRoot.Size - (Vector2.One * ScreenMargin * 2f);
        float fixedHeight = _card.GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        float height = Mathf.Max(0f, Mathf.Min(_columns.GetCombinedMinimumSize().Y, room.Y - fixedHeight));
        _card.CustomMinimumSize = new Vector2(Mathf.Min(CardWidth, room.X), 0f);
        _scroll.CustomMinimumSize = new Vector2(0f, height);
    }

    private void OnBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            Close();
        }
    }

    private void AddSection(VBoxContainer column, ControlsSection section)
    {
        Label header = _sectionHeaderScene.Instantiate<Label>();
        header.Name = $"Section_{section.Title}";
        header.Text = section.Title.ToUpperInvariant();
        column.AddChild(header);

        foreach (ControlsEntry entry in section.Entries)
        {
            HBoxContainer row = _entryRowScene.Instantiate<HBoxContainer>();
            column.AddChild(row);

            HBoxContainer keys = row.GetNode<HBoxContainer>("%Keys");
            foreach (string key in entry.Keys)
            {
                UiKit.HotkeyBadge(keys, key, UiTextStyle.BadgeLarge, 18f);
            }

            row.GetNode<Label>("%Description").Text = entry.Description;
        }
    }
}
