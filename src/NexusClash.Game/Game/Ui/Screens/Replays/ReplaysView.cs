using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using NexusClash.App;
using NexusClash.Systems.Replays;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Replays;

namespace NexusClash.Ui.Screens.Replays;

/// <summary>
/// The Replays screen off the title menu, authored in replays.tscn: every saved Replay in
/// <see cref="Library"/>, newest first, one <see cref="ReplayRow"/> each. The player can watch a
/// Replay this Game version recorded, mark one Kept so it is never removed automatically, or
/// delete one. Asks to be closed through <see cref="CloseRequested"/>.
/// </summary>
public sealed partial class ReplaysView : Panel
{
    [Signal]
    public delegate void CloseRequestedEventHandler();

    [Export] private UiPanel _card = null!;
    [Export] private VBoxContainer _list = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Label _emptyText = null!;
    [Export] private Label _statusText = null!;
    [Export] private UiButton _closeButton = null!;

    private readonly List<ReplayRow> _rows = new();

    /// <summary>Where the listed Replays are read from; tests point it at a folder of their own.</summary>
    public ReplayLibrary Library { get; set; } = ReplayLibrary.Default;

    public UiPanel Card => _card;
    public IReadOnlyList<ReplayRow> Rows => _rows;
    /// <summary>Shown when there are no Replays to list.</summary>
    public Label EmptyText => _emptyText;
    /// <summary>Why the last Watch failed; hidden otherwise.</summary>
    public Label StatusText => _statusText;
    public UiButton CloseButton => _closeButton;
    public bool IsOpen => Visible;

    /// <summary>Lists the Replays afresh and shows the screen.</summary>
    public void Open()
    {
        SetStatus(string.Empty);
        Refresh();
        Visible = true;
        if (_closeButton.IsInsideTree())
        {
            _closeButton.GrabFocus();
        }
    }

    public void Close() => Visible = false;

    /// <summary>Lists the Replays in <see cref="Library"/>, newest first.</summary>
    public void Refresh()
    {
        // A row may be the one whose button asked for this, so it goes at the end of the frame.
        foreach (ReplayRow row in _rows)
        {
            row.Visible = false;
            row.QueueFree();
        }

        _rows.Clear();
        foreach (ReplayEntry entry in Library.List())
        {
            ReplayRow row = _rowScene.Instantiate<ReplayRow>();
            _list.AddChild(row);
            row.Display(entry);
            row.WatchRequested += Watch;
            row.DeleteRequested += Delete;
            row.KeptChosen += SetKept;
            _rows.Add(row);
        }

        _emptyText.Visible = _rows.Count == 0;
    }

    public void OnClosePressed() => EmitSignal(SignalName.CloseRequested);

    private void Watch(ReplayEntry entry)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        try
        {
            SetStatus(ReplayPlayer.Watch(this, ReplayLibrary.Load(entry.Path)));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            SetStatus($"This Replay can't be read: {ex.Message}");
        }
    }

    private void Delete(ReplayEntry entry)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Change(() => ReplayLibrary.Delete(entry.Path));
    }

    private void SetKept(ReplayEntry entry, bool kept)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Change(() => ReplayLibrary.SetKept(entry.Path, kept));
    }

    private void Change(Action change)
    {
        try
        {
            change();
            SetStatus(string.Empty);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            SetStatus($"This Replay can't be changed: {ex.Message}");
        }

        Refresh();
        if (_closeButton.IsInsideTree())
        {
            _closeButton.GrabFocus();
        }
    }

    private void SetStatus(string text)
    {
        UiKit.SetText(_statusText, text);
        _statusText.Visible = text.Length > 0;
    }
}
