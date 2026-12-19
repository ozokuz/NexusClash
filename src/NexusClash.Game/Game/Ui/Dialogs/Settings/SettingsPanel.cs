using System;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// The shared Settings panel (master volume, UI scale, quality, fullscreen), opened from
/// the title screen and the pause menu. Its layout is authored in settings_panel.tscn;
/// changes apply and save immediately via GameSettings.
/// </summary>
public sealed partial class SettingsPanel : CanvasLayer
{
    public const int SortingOrder = 55;
    public const string ScenePath = "res://Game/Ui/Dialogs/Settings/settings_panel.tscn";

    /// <summary>The panel living in <paramref name="context"/>'s tree, if one was opened there.</summary>
    public static SettingsPanel? Find(Node? context) => UiGroups.First<SettingsPanel>(context, UiGroups.SettingsPanel);

    public static bool IsOpenIn(Node? context) => Find(context)?.IsOpen == true;

    public new event Action<bool> VisibilityChanged = null!;

    [Export] private Control screenRoot = null!;
    [Export] private UiPanel card = null!;
    [Export] private HSlider volumeSlider = null!;
    [Export] private Label volumeValueLabel = null!;
    [Export] private HSlider uiScaleSlider = null!;
    [Export] private Label uiScaleValueLabel = null!;
    [Export] private UiButton qualityLowButton = null!;
    [Export] private UiButton qualityMediumButton = null!;
    [Export] private UiButton qualityHighButton = null!;
    [Export] private UiButton fullscreenToggle = null!;
    [Export] private Panel fullscreenKnob = null!;
    [Export] private UiButton doneButton = null!;
    private UiButton[]? qualityButtons;
    private bool isOpen;
    private bool refreshing;
    private bool joined;

    public bool IsOpen => isOpen;
    public int SortingLayer => Layer;
    public UiPanel Card => card;
    public HSlider VolumeSlider => volumeSlider;
    public Label VolumeValueLabel => volumeValueLabel;
    public HSlider UiScaleSlider => uiScaleSlider;
    public Label UiScaleValueLabel => uiScaleValueLabel;
    public UiButton[] QualityButtons => qualityButtons ??= new[] { qualityLowButton, qualityMediumButton, qualityHighButton };
    public UiButton FullscreenToggle => fullscreenToggle;
    public UiButton DoneButton => doneButton;

    /// <summary>Returns the scene's panel, instancing settings_panel.tscn under <paramref name="parent"/> the first time.</summary>
    public static SettingsPanel Ensure(Node parent) => UiGroups.Ensure<SettingsPanel>(parent, UiGroups.SettingsPanel, ScenePath);

    private GameSettings? subscribedSettings;

    public override void _EnterTree()
    {
        if (!UiGroups.JoinAsOnly(this, UiGroups.SettingsPanel))
        {
            return;
        }

        joined = true;
        subscribedSettings = GameSettings.From(this);
        if (subscribedSettings != null)
        {
            subscribedSettings.Changed += RefreshControls;
        }
        RefreshControls();
    }

    public override void _ExitTree()
    {
        if (!joined)
        {
            return;
        }

        joined = false;
        if (subscribedSettings != null)
        {
            subscribedSettings.Changed -= RefreshControls;
            subscribedSettings = null;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!isOpen || MatchFlowController.Find(this) != null)
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            if (ControlsOverlay.Find(this) is ControlsOverlay controls && (controls.IsOpen || controls.ClosedThisFrame))
            {
                return;
            }

            Close();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    private void SetOpen(bool open)
    {
        if (isOpen == open)
        {
            return;
        }

        isOpen = open;
        if (open)
        {
            RefreshControls();
        }

        screenRoot.Visible = open;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        VisibilityChanged?.Invoke(open);
    }

    public void RefreshControls()
    {
        refreshing = true;
        try
        {
            GameSettings? settings = subscribedSettings ?? GameSettings.From(this);
            float volume = settings?.MasterVolume ?? GameSettings.DefaultMasterVolume;
            volumeSlider.SetValueNoSignal(GameSettings.VolumePercent(volume));
            volumeValueLabel.Text = $"{GameSettings.VolumePercent(volume)}%";

            float uiScale = settings?.UiScale ?? GameSettings.DefaultUiScale;
            uiScaleSlider.SetValueNoSignal(GameSettings.UiScalePercent(uiScale));
            uiScaleValueLabel.Text = $"{GameSettings.UiScalePercent(uiScale)}%";

            QualityPreset quality = settings?.Quality ?? GameSettings.DefaultQuality;
            UiButton[] buttons = QualityButtons;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = i == (int)quality;
                buttons[i].ThemeTypeVariation = selected ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
                buttons[i].Label.ThemeTypeVariation = (selected ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
            }

            bool on = settings?.Fullscreen ?? GameSettings.DefaultFullscreen;
            fullscreenToggle.ThemeTypeVariation = on ? UiStyles.ToggleOnButton : UiStyles.ToggleButton;
            fullscreenKnob.Position = new Vector2(on ? 24f : 4f, 4f);
        }
        finally
        {
            refreshing = false;
        }
    }

    private void OnBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            Close();
        }
    }

    private void OnVolumeChanged(double percent)
    {
        if (refreshing)
        {
            return;
        }

        (subscribedSettings ?? GameSettings.From(this))?.SetMasterVolume((float)(percent / 100.0));
        RefreshControls();
    }

    private void OnUiScaleChanged(double percent)
    {
        if (refreshing)
        {
            return;
        }

        (subscribedSettings ?? GameSettings.From(this))?.SetUiScale((float)(percent / 100.0));
        RefreshControls();
    }

    private void OnQualityPressed(int preset)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        (subscribedSettings ?? GameSettings.From(this))?.SetQuality((QualityPreset)preset);
        RefreshControls();
    }

    private void OnFullscreenPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        GameSettings? settings = subscribedSettings ?? GameSettings.From(this);
        settings?.SetFullscreen(!settings.Fullscreen);
        RefreshControls();
    }
}
