using System;
using Godot;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Screens.Replays;

/// <summary>
/// One saved Replay on the Replays screen, authored in replay_row.tscn: its date, Format, Seats,
/// Map seed, length and winner, a Kept toggle, Watch and Delete. A Replay from another Game version
/// is greyed out with a note saying which version recorded it, and can't be watched.
/// </summary>
public sealed partial class ReplayRow : HBoxContainer
{
    [Export] private Label _dateText = null!;
    [Export] private Label _detailText = null!;
    [Export] private Label _winnerText = null!;
    [Export] private Label _versionNote = null!;
    [Export] private MatchToggleRow _keptToggle = null!;
    [Export] private UiButton _watchButton = null!;
    [Export] private UiButton _deleteButton = null!;

    private ReplayEntry? _entry;

    public event Action<ReplayEntry>? WatchRequested;
    public event Action<ReplayEntry>? DeleteRequested;

    /// <summary>Raised with the Replay and whether the player now wants it Kept.</summary>
    public event Action<ReplayEntry, bool>? KeptChosen;

    public ReplayEntry? Entry => _entry;
    public Label DateText => _dateText;
    public Label DetailText => _detailText;
    public Label WinnerText => _winnerText;
    public Label VersionNote => _versionNote;
    public MatchToggleRow KeptToggle => _keptToggle;
    public UiButton WatchButton => _watchButton;
    public UiButton DeleteButton => _deleteButton;

    /// <summary>True when another Game version recorded the Replay, so this build can't play it.</summary>
    public bool IsGreyedOut { get; private set; }

    public override void _Ready()
    {
        _keptToggle.ToggleChosen += OnKeptChosen;
    }

    /// <summary>Shows <paramref name="shown"/>.</summary>
    public void Display(ReplayEntry shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        _entry = shown;
        ReplayHeader header = shown.Header;
        IsGreyedOut = !header.IsPlayable;
        UiKit.SetText(_dateText, ReplayDescriptions.Date(header));
        UiKit.SetText(_detailText, ReplayDescriptions.Detail(header));
        UiKit.SetText(_winnerText, ReplayDescriptions.Winner(header));
        UiKit.SetText(_versionNote, ReplayDescriptions.VersionNote(header));
        _versionNote.Visible = IsGreyedOut;
        _dateText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallBold.Variation;
        _detailText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallMuted.Variation;
        _winnerText.ThemeTypeVariation = IsGreyedOut ? UiTextStyle.SmallDim.Variation : UiTextStyle.SmallMuted.Variation;
        _keptToggle.Display(header.Kept);
        _watchButton.Interactable = !IsGreyedOut;
    }

    public void OnWatchPressed()
    {
        if (_entry != null && !IsGreyedOut)
        {
            WatchRequested?.Invoke(_entry);
        }
    }

    public void OnDeletePressed()
    {
        if (_entry != null)
        {
            DeleteRequested?.Invoke(_entry);
        }
    }

    private void OnKeptChosen(bool kept)
    {
        if (_entry != null)
        {
            KeptChosen?.Invoke(_entry, kept);
        }
    }
}
