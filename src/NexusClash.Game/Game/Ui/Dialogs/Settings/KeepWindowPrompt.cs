using System;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>Asks whether to keep a window that was just changed, authored in settings_panel.tscn. Without an answer it goes back, as a player who sees nothing can't give one.</summary>
public sealed partial class KeepWindowPrompt : Panel
{
    public const float Seconds = 15f;

    [Export] private Label _detail = null!;
    [Export] private UiButton _keepButton = null!;
    [Export] private UiButton _backButton = null!;

    private float _endsAt;

    /// <summary>Raised once with whether to keep it.</summary>
    public event Action<bool>? Answered;

    /// <summary>The seconds it counts in; null for the wall clock, as the game's own time stands still in a pause.</summary>
    public Func<float>? Clock { get; set; }

    public bool IsOpen => Visible;
    public UiButton KeepButton => _keepButton;
    public UiButton BackButton => _backButton;
    public string DetailText => _detail.Text;

    private float Now => Clock?.Invoke() ?? (Time.GetTicksMsec() / 1000f);

    public void Open()
    {
        _endsAt = Now + Seconds;
        Visible = true;
        ShowTime();
        _keepButton.GrabFocus();
    }

    public void Answer(bool keeps)
    {
        if (Visible)
        {
            Visible = false;
            Answered?.Invoke(keeps);
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        if (Now >= _endsAt)
        {
            Answer(false);
            return;
        }

        ShowTime();
    }

    private void ShowTime() => UiKit.SetText(_detail, $"It goes back as it was in {Mathf.CeilToInt(_endsAt - Now)} s.");

    // Connected to the buttons in settings_panel.tscn.
    private void OnKeepPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Answer(true);
    }

    private void OnBackPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Answer(false);
    }
}
