using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Factions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Picks a Seat's Faction over Match setup, authored in faction_picker.tscn: every Faction in the
/// catalogue's order, one <see cref="FactionPickerRow"/> each, under a search field that keeps the
/// focus. Typing filters the list, Up, Down, Page Up and Page Down move the mark, Enter picks the
/// marked Faction and Escape cancels; a click picks too. The owner closes it on either signal.
/// </summary>
public sealed partial class FactionPickerView : Panel
{
    /// <summary>The Faction at <paramref name="index"/> of the offered ones was picked.</summary>
    [Signal]
    public delegate void FactionPickedEventHandler(int index);

    [Signal]
    public delegate void CancelRequestedEventHandler();

    [Export] private Label _heading = null!;
    [Export] private LineEdit _search = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private VBoxContainer _list = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Label _emptyText = null!;
    [Export] private UiButton _cancelButton = null!;

    private readonly List<FactionPickerRow> _rows = [];

    public bool IsOpen => Visible;
    public Label Heading => _heading;
    public LineEdit SearchField => _search;
    public ScrollContainer Scroll => _scroll;
    /// <summary>One row for each offered Faction, in order; those the search leaves out are hidden.</summary>
    public IReadOnlyList<FactionPickerRow> Rows => _rows;
    /// <summary>The row Enter picks; null when the search finds nothing.</summary>
    public FactionPickerRow? MarkedRow { get; private set; }
    /// <summary>Shown when the search finds nothing.</summary>
    public Label EmptyText => _emptyText;
    public UiButton CancelButton => _cancelButton;

    /// <summary>
    /// Offers <paramref name="factions"/> for the Seat called <paramref name="seat"/>, with the mark on
    /// the one at <paramref name="current"/>.
    /// </summary>
    public void Open(string seat, IReadOnlyList<FactionDefinition> factions, int current)
    {
        ArgumentNullException.ThrowIfNull(factions);
        _heading.Text = $"Faction for the {seat}";
        ListFactions(factions, current);
        _search.Text = string.Empty;
        _emptyText.Visible = false;
        Visible = true;
        Mark(current >= 0 && current < _rows.Count ? _rows[current] : null);
        _search.GrabFocus();
    }

    /// <summary>Hides the picker without picking anything.</summary>
    public void Close()
    {
        Visible = false;
        Clear();
    }

    private void ListFactions(IReadOnlyList<FactionDefinition> factions, int current)
    {
        Clear();
        for (int i = 0; i < factions.Count; i++)
        {
            FactionPickerRow row = _rowScene.Instantiate<FactionPickerRow>();
            _list.AddChild(row);
            row.Display(factions[i], i == current);
            row.Clicked += Pick;
            _rows.Add(row);
        }
    }

    private void Clear()
    {
        MarkedRow = null;
        // A row may be the one whose click asked for this, so it goes at the end of the frame.
        foreach (FactionPickerRow row in _rows)
        {
            row.Visible = false;
            row.QueueFree();
        }

        _rows.Clear();
    }

    private void Pick(FactionPickerRow row) => EmitSignal(SignalName.FactionPicked, _rows.IndexOf(row));

    private void OnSearchChanged(string text)
    {
        string search = text.Trim();
        FactionPickerRow? first = null;
        FactionPickerRow? named = null;
        foreach (FactionPickerRow row in _rows)
        {
            row.Visible = row.Matches(search);
            if (!row.Visible)
            {
                continue;
            }

            first ??= row;
            if (named == null && row.NameLabel.Text.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                named = row;
            }
        }

        // A Faction called what was typed comes before one that only mentions it.
        Mark(named ?? first);
        _emptyText.Visible = first == null;
    }

    private void OnSearchInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Up:
                MoveMark(-1);
                break;
            case Key.Down:
                MoveMark(1);
                break;
            case Key.Pageup:
                MoveMark(-RowsPerPage);
                break;
            case Key.Pagedown:
                MoveMark(RowsPerPage);
                break;
            case Key.Enter or Key.KpEnter:
                if (MarkedRow != null && !key.Echo)
                {
                    Pick(MarkedRow);
                }

                break;
            case Key.Escape:
                EmitSignal(SignalName.CancelRequested);
                break;
            default:
                return;
        }

        _search.AcceptEvent();
    }

    private void OnSearchFocused() => _search.Edit();

    private void OnCancelPressed() => EmitSignal(SignalName.CancelRequested);

    private int RowsPerPage => MarkedRow == null ? 1 : Math.Max(1, (int)(_scroll.Size.Y / MarkedRow.Size.Y) - 1);

    /// <summary>Moves the mark <paramref name="steps"/> listed rows down (up when negative), stopping at the ends.</summary>
    private void MoveMark(int steps)
    {
        List<FactionPickerRow> listed = _rows.FindAll(row => row.Visible);
        if (listed.Count > 0)
        {
            int from = MarkedRow == null ? 0 : listed.IndexOf(MarkedRow);
            Mark(listed[Math.Clamp(from + steps, 0, listed.Count - 1)]);
        }
    }

    private void Mark(FactionPickerRow? row)
    {
        MarkedRow?.SetMarked(false);
        MarkedRow = row;
        row?.SetMarked(true);
        ShowMarkedRow();
    }

    /// <summary>Scrolls to the marked row; also called when the list is laid out again, which moves the rows.</summary>
    private void ShowMarkedRow()
    {
        if (MarkedRow != null)
        {
            _scroll.EnsureControlVisible(MarkedRow);
        }
    }
}
