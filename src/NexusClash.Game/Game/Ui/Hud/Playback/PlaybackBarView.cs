using NexusClash.Simulation;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Hud.Playback;

/// <summary>
/// The playback bar, authored in playback_bar.tscn: a pause button and one segment per speed step
/// (0.5× to 8×) for a match no human plays. Speed buttons are instanced from <c>speedButtonScene</c>
/// because the steps come from the match rules. Hidden whenever a human holds a Seat. Playing a
/// Replay it also shows Restart, a timeline to seek on, backward or ahead, and the match time, and says when the
/// Replay goes out of sync.
/// </summary>
public sealed partial class PlaybackBarView : Node
{
    [Export] private UiPanel _panel = null!;
    [Export] private HBoxContainer _controls = null!;
    [Export] private UiButton _pauseButton = null!;
    [Export] private HBoxContainer _speedRow = null!;
    [Export] private PackedScene _speedButtonScene = null!;
    [Export] private HBoxContainer _replayControls = null!;
    [Export] private UiButton _restartButton = null!;
    [Export] private HSlider _timeline = null!;
    [Export] private Label _timeLabel = null!;
    [Export] private Label _replayStatus = null!;

    private readonly List<UiButton> _speedButtons = new();
    private MatchController? _match;
    private ReplayPlayer? _replay;
    private bool _draggingTimeline;

    public UiPanel Panel => _panel;
    public bool IsShown => _panel.IsVisibleInTree();

    /// <summary>The bar's row of controls, with the Replay controls in it.</summary>
    public HBoxContainer Controls => _controls;
    public UiButton PauseButton => _pauseButton;
    public IReadOnlyList<UiButton> SpeedButtons => _speedButtons;
    public float SelectedSpeed => _match?.PlaybackSpeed ?? 1f;
    public HBoxContainer ReplayControls => _replayControls;
    public UiButton RestartButton => _restartButton;
    public HSlider Timeline => _timeline;
    public Label TimeLabel => _timeLabel;

    /// <summary>"This Replay is out of sync", shown once playback stops on a hash mismatch.</summary>
    public Label ReplayStatus => _replayStatus;

    /// <summary>Adds the Replay controls for <paramref name="player"/>; call after <see cref="Bind"/>.</summary>
    public void BindReplay(ReplayPlayer player)
    {
        UnbindReplay();
        _replay = player;
        _replayControls.Visible = true;
        _timeline.MaxValue = Mathf.Max(1, player.LengthTicks);
        _replayStatus.Text = ReplayPlayer.OutOfSyncMessage;
        _replayStatus.Visible = player.IsOutOfSync;
        player.OutOfSync += ShowOutOfSync;
        RefreshReplay();
    }

    /// <summary>Connected to the Restart button's pressed signal in playback_bar.tscn.</summary>
    public void OnRestartPressed()
    {
        if (_replay == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ReplayPlayer.Restart();
    }

    /// <summary>Connected to the timeline's drag_started signal: it stops following playback while held.</summary>
    public void OnTimelineDragStarted() => _draggingTimeline = true;

    /// <summary>Connected to the timeline's drag_ended signal: seeks, backward or ahead, to where it was let go.</summary>
    public void OnTimelineDragEnded(bool valueChanged)
    {
        _draggingTimeline = false;
        if (_replay != null && valueChanged)
        {
            _replay.SeekTo((long)_timeline.Value);
        }

        RefreshReplay();
    }

    public override void _Process(double delta)
    {
        if (_replay != null && !_draggingTimeline)
        {
            RefreshReplay();
        }
    }

    /// <summary>"1:05 / 12:30", match time played and the Replay's length.</summary>
    public static string TimeText(long tick, long lengthTicks) =>
        $"{Clock(tick)} / {Clock(lengthTicks)}";

    private static string Clock(long ticks)
    {
        long seconds = ticks / TickRate.TicksPerSecond;
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    private void RefreshReplay()
    {
        if (_replay == null)
        {
            return;
        }

        _timeline.SetValueNoSignal(_replay.CurrentTick);
        _timeLabel.Text = TimeText(_replay.CurrentTick, _replay.LengthTicks);
    }

    private void ShowOutOfSync() => _replayStatus.Visible = true;

    private void UnbindReplay()
    {
        if (_replay != null)
        {
            _replay.OutOfSync -= ShowOutOfSync;
        }

        _replay = null;
        _replayControls.Visible = false;
        _replayStatus.Visible = false;
    }

    /// <summary>Shows the bar for <paramref name="target"/> when it can change speed; hides it otherwise.</summary>
    public void Bind(MatchController target)
    {
        Unbind();
        _panel.Visible = target.CanChangePlaybackSpeed;
        if (!_panel.Visible)
        {
            return;
        }

        _match = target;
        foreach (float speed in target.PlaybackSpeeds)
        {
            UiButton button = _speedButtonScene.Instantiate<UiButton>();
            _speedRow.AddChild(button);
            button.Text = SpeedLabel(speed);
            button.Pressed += () => SelectSpeed(speed);
            _speedButtons.Add(button);
        }

        _match.PlaybackChanged += Refresh;
        Refresh();
    }

    public override void _Ready()
    {
        UiKit.AddTooltip(_pauseButton, new TooltipContent
        {
            Title = "Pause",
            Body = "Pause or resume the match."
        });
    }

    public override void _ExitTree()
    {
        Unbind();
        UnbindReplay();
    }

    /// <summary>"0.5×", "1×", "8×".</summary>
    public static string SpeedLabel(float speed) => speed.ToString("0.##", CultureInfo.InvariantCulture) + "×";

    /// <summary>Connected to the pause button's pressed signal in playback_bar.tscn.</summary>
    public void OnPausePressed()
    {
        if (_match == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _match.SetPlaybackPaused(!_match.IsPlaybackPaused);
    }

    private void SelectSpeed(float speed)
    {
        if (_match == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _match.SetPlaybackSpeed(speed);
    }

    private void Refresh()
    {
        if (_match == null)
        {
            return;
        }

        if (_pauseButton.IconRect is TextureRect icon)
        {
            icon.Texture = UiIcons.Get(_match.IsPlaybackPaused ? UiIcon.Play : UiIcon.Pause);
        }

        IReadOnlyList<float> speeds = _match.PlaybackSpeeds;
        for (int i = 0; i < _speedButtons.Count; i++)
        {
            bool selected = speeds[i] == _match.PlaybackSpeed;
            _speedButtons[i].ThemeTypeVariation = selected ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            _speedButtons[i].Label.ThemeTypeVariation = (selected ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
        }
    }

    private void Unbind()
    {
        if (_match != null)
        {
            _match.PlaybackChanged -= Refresh;
        }

        _match = null;

        foreach (UiButton button in _speedButtons)
        {
            button.GetParent()?.RemoveChild(button);
            button.QueueFree();
        }
        _speedButtons.Clear();
    }
}
