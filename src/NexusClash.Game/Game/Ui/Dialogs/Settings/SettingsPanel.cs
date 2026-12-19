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

    [Export] private Control _screenRoot = null!;
    [Export] private UiPanel _card = null!;
    [Export] private HSlider _volumeSlider = null!;
    [Export] private Label _volumeValueLabel = null!;
    [Export] private HSlider _uiScaleSlider = null!;
    [Export] private Label _uiScaleValueLabel = null!;
    [Export] private UiButton _qualityLowButton = null!;
    [Export] private UiButton _qualityMediumButton = null!;
    [Export] private UiButton _qualityHighButton = null!;
    [Export] private UiButton _fullscreenToggle = null!;
    [Export] private Panel _fullscreenKnob = null!;
    [Export] private UiButton _doneButton = null!;
    private UiButton[]? _qualityButtons;
    private bool _isOpen;
    private bool _refreshing;
    private bool _joined;

    public bool IsOpen => _isOpen;
    public int SortingLayer => Layer;
    public UiPanel Card => _card;
    public HSlider VolumeSlider => _volumeSlider;
    public Label VolumeValueLabel => _volumeValueLabel;
    public HSlider UiScaleSlider => _uiScaleSlider;
    public Label UiScaleValueLabel => _uiScaleValueLabel;
    public UiButton[] QualityButtons => _qualityButtons ??= new[] { _qualityLowButton, _qualityMediumButton, _qualityHighButton };
    public UiButton FullscreenToggle => _fullscreenToggle;
    public UiButton DoneButton => _doneButton;

    /// <summary>Returns the scene's panel, instancing settings_panel.tscn under <paramref name="parent"/> the first time.</summary>
    public static SettingsPanel Ensure(Node parent) => UiGroups.Ensure<SettingsPanel>(parent, UiGroups.SettingsPanel, ScenePath);

    private GameSettings? _subscribedSettings;

    public override void _EnterTree()
    {
        if (!UiGroups.JoinAsOnly(this, UiGroups.SettingsPanel))
        {
            return;
        }

        _joined = true;
        _subscribedSettings = GameSettings.From(this);
        if (_subscribedSettings != null)
        {
            _subscribedSettings.Changed += RefreshControls;
        }
        RefreshControls();
    }

    public override void _ExitTree()
    {
        if (!_joined)
        {
            return;
        }

        _joined = false;
        if (_subscribedSettings != null)
        {
            _subscribedSettings.Changed -= RefreshControls;
            _subscribedSettings = null;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_isOpen || MatchFlowController.Find(this) != null)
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
        if (_isOpen == open)
        {
            return;
        }

        _isOpen = open;
        if (open)
        {
            RefreshControls();
        }

        _screenRoot.Visible = open;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        VisibilityChanged?.Invoke(open);
    }

    public void RefreshControls()
    {
        _refreshing = true;
        try
        {
            GameSettings? settings = _subscribedSettings ?? GameSettings.From(this);
            float volume = settings?.MasterVolume ?? GameSettings.DefaultMasterVolume;
            _volumeSlider.SetValueNoSignal(GameSettings.VolumePercent(volume));
            _volumeValueLabel.Text = $"{GameSettings.VolumePercent(volume)}%";

            float uiScale = settings?.UiScale ?? GameSettings.DefaultUiScale;
            _uiScaleSlider.SetValueNoSignal(GameSettings.UiScalePercent(uiScale));
            _uiScaleValueLabel.Text = $"{GameSettings.UiScalePercent(uiScale)}%";

            QualityPreset quality = settings?.Quality ?? GameSettings.DefaultQuality;
            UiButton[] buttons = QualityButtons;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selected = i == (int)quality;
                buttons[i].ThemeTypeVariation = selected ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
                buttons[i].Label.ThemeTypeVariation = (selected ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
            }

            bool on = settings?.Fullscreen ?? GameSettings.DefaultFullscreen;
            _fullscreenToggle.ThemeTypeVariation = on ? UiStyles.ToggleOnButton : UiStyles.ToggleButton;
            _fullscreenKnob.Position = new Vector2(on ? 24f : 4f, 4f);
        }
        finally
        {
            _refreshing = false;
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
        if (_refreshing)
        {
            return;
        }

        (_subscribedSettings ?? GameSettings.From(this))?.SetMasterVolume((float)(percent / 100.0));
        RefreshControls();
    }

    private void OnUiScaleChanged(double percent)
    {
        if (_refreshing)
        {
            return;
        }

        (_subscribedSettings ?? GameSettings.From(this))?.SetUiScale((float)(percent / 100.0));
        RefreshControls();
    }

    private void OnQualityPressed(int preset)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        (_subscribedSettings ?? GameSettings.From(this))?.SetQuality((QualityPreset)preset);
        RefreshControls();
    }

    private void OnFullscreenPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        GameSettings? settings = _subscribedSettings ?? GameSettings.From(this);
        settings?.SetFullscreen(!settings.Fullscreen);
        RefreshControls();
    }
}
