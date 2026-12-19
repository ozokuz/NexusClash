using System;
using Godot;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Ui.Screens.Replays;

/// <summary>
/// One saved Replay on the Replays screen, authored in replay_row.tscn: its date, Format, Seats,
/// Map seed, length and winner, a Kept toggle, Watch and Delete. A Replay from another Game version
/// is greyed out with a note saying which version recorded it, and can't be watched.
/// </summary>
public sealed partial class ReplayRow : HBoxContainer
{
    [Export] private Label dateText = null!;
    [Export] private Label detailText = null!;
    [Export] private Label winnerText = null!;
    [Export] private Label versionNote = null!;
    [Export] private MatchToggleRow keptToggle = null!;
    [Export] private UiButton watchButton = null!;
    [Export] private UiButton deleteButton = null!;

    private ReplayEntry? entry;

    public event Action<ReplayEntry>? WatchRequested;
    public event Action<ReplayEntry>? DeleteRequested;

    /// <summary>Raised with the Replay and whether the player now wants it Kept.</summary>
    public event Action<ReplayEntry, bool>? KeptChosen;

    public ReplayEntry? Entry => entry;
    public Label DateText => dateText;
    public Label DetailText => detailText;
    public Label WinnerText => winnerText;
    public Label VersionNote => versionNote;
    public MatchToggleRow KeptToggle => keptToggle;
    public UiButton WatchButton => watchButton;
    public UiButton DeleteButton => deleteButton;

    /// <summary>True when another Game version recorded the Replay, so this build can't play it.</summary>
    public bool IsGreyedOut { get; private set; }

    public override void _Ready()
    {
        keptToggle.ToggleChosen += OnKeptChosen;
    }

    /// <summary>Shows <paramref name="shown"/>.</summary>
    public void Display(ReplayEntry shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        entry = shown;
        ReplayHeader header = shown.Header;
        IsGreyedOut = !header.IsPlayable;
        UiKit.SetText(dateText, ReplayDescriptions.Date(header));
        UiKit.SetText(detailText, ReplayDescriptions.Detail(header));
        UiKit.SetText(winnerText, ReplayDescriptions.Winner(header));
        UiKit.SetText(versionNote, ReplayDescriptions.VersionNote(header));
        versionNote.Visible = IsGreyedOut;
        dateText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallBold.Variation;
        detailText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallMuted.Variation;
        winnerText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallMuted.Variation;
        keptToggle.Display(header.Kept);
        watchButton.Interactable = !IsGreyedOut;
    }

    public void OnWatchPressed()
    {
        if (entry != null && !IsGreyedOut)
        {
            WatchRequested?.Invoke(entry);
        }
    }

    public void OnDeletePressed()
    {
        if (entry != null)
        {
            DeleteRequested?.Invoke(entry);
        }
    }

    private void OnKeptChosen(bool kept)
    {
        if (entry != null)
        {
            KeptChosen?.Invoke(entry, kept);
        }
    }
}
