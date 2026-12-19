using NexusClash.Simulation;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Kit;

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
    [Export] private UiPanel panel = null!;
    [Export] private HBoxContainer controls = null!;
    [Export] private UiButton pauseButton = null!;
    [Export] private HBoxContainer speedRow = null!;
    [Export] private PackedScene speedButtonScene = null!;
    [Export] private HBoxContainer replayControls = null!;
    [Export] private UiButton restartButton = null!;
    [Export] private HSlider timeline = null!;
    [Export] private Label timeLabel = null!;
    [Export] private Label replayStatus = null!;

    private readonly List<UiButton> speedButtons = new();
    private MatchController? match;
    private ReplayPlayer? replay;
    private bool draggingTimeline;

    public UiPanel Panel => panel;
    public bool IsShown => panel.IsVisibleInTree();

    /// <summary>The bar's row of controls, with the Replay controls in it.</summary>
    public HBoxContainer Controls => controls;
    public UiButton PauseButton => pauseButton;
    public IReadOnlyList<UiButton> SpeedButtons => speedButtons;
    public float SelectedSpeed => match?.PlaybackSpeed ?? 1f;
    public HBoxContainer ReplayControls => replayControls;
    public UiButton RestartButton => restartButton;
    public HSlider Timeline => timeline;
    public Label TimeLabel => timeLabel;

    /// <summary>"This Replay is out of sync", shown once playback stops on a hash mismatch.</summary>
    public Label ReplayStatus => replayStatus;

    /// <summary>Adds the Replay controls for <paramref name="player"/>; call after <see cref="Bind"/>.</summary>
    public void BindReplay(ReplayPlayer player)
    {
        UnbindReplay();
        replay = player;
        replayControls.Visible = true;
        timeline.MaxValue = Mathf.Max(1, player.LengthTicks);
        replayStatus.Text = ReplayPlayer.OutOfSyncMessage;
        replayStatus.Visible = player.IsOutOfSync;
        player.OutOfSync += ShowOutOfSync;
        RefreshReplay();
    }

    /// <summary>Connected to the Restart button's pressed signal in playback_bar.tscn.</summary>
    public void OnRestartPressed()
    {
        if (replay == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ReplayPlayer.Restart();
    }

    /// <summary>Connected to the timeline's drag_started signal: it stops following playback while held.</summary>
    public void OnTimelineDragStarted() => draggingTimeline = true;

    /// <summary>Connected to the timeline's drag_ended signal: seeks, backward or ahead, to where it was let go.</summary>
    public void OnTimelineDragEnded(bool valueChanged)
    {
        draggingTimeline = false;
        if (replay != null && valueChanged)
        {
            replay.SeekTo((long)timeline.Value);
        }

        RefreshReplay();
    }

    public override void _Process(double delta)
    {
        if (replay != null && !draggingTimeline)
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
        if (replay == null)
        {
            return;
        }

        timeline.SetValueNoSignal(replay.CurrentTick);
        timeLabel.Text = TimeText(replay.CurrentTick, replay.LengthTicks);
    }

    private void ShowOutOfSync() => replayStatus.Visible = true;

    private void UnbindReplay()
    {
        if (replay != null)
        {
            replay.OutOfSync -= ShowOutOfSync;
        }

        replay = null;
        replayControls.Visible = false;
        replayStatus.Visible = false;
    }

    /// <summary>Shows the bar for <paramref name="target"/> when it can change speed; hides it otherwise.</summary>
    public void Bind(MatchController target)
    {
        Unbind();
        panel.Visible = target.CanChangePlaybackSpeed;
        if (!panel.Visible)
        {
            return;
        }

        match = target;
        foreach (float speed in target.PlaybackSpeeds)
        {
            UiButton button = speedButtonScene.Instantiate<UiButton>();
            speedRow.AddChild(button);
            button.Text = SpeedLabel(speed);
            button.Pressed += () => SelectSpeed(speed);
            speedButtons.Add(button);
        }

        match.PlaybackChanged += Refresh;
        Refresh();
    }

    public override void _Ready()
    {
        UiKit.AddTooltip(pauseButton, new TooltipContent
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
        if (match == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.SetPlaybackPaused(!match.IsPlaybackPaused);
    }

    private void SelectSpeed(float speed)
    {
        if (match == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.SetPlaybackSpeed(speed);
    }

    private void Refresh()
    {
        if (match == null)
        {
            return;
        }

        if (pauseButton.IconRect is TextureRect icon)
        {
            icon.Texture = UiIcons.Get(match.IsPlaybackPaused ? UiIcon.Play : UiIcon.Pause);
        }

        IReadOnlyList<float> speeds = match.PlaybackSpeeds;
        for (int i = 0; i < speedButtons.Count; i++)
        {
            bool selected = speeds[i] == match.PlaybackSpeed;
            speedButtons[i].ThemeTypeVariation = selected ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            speedButtons[i].Label.ThemeTypeVariation = (selected ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
        }
    }

    private void Unbind()
    {
        if (match != null)
        {
            match.PlaybackChanged -= Refresh;
        }

        match = null;

        foreach (UiButton button in speedButtons)
        {
            button.GetParent()?.RemoveChild(button);
            button.QueueFree();
        }
        speedButtons.Clear();
    }
}
