using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup's list of connected Guests, authored in lan_roster_view.tscn: one dropdown row per
/// Guest ("Guest 2 (you)") showing the Seat it holds or Spectate. The Host can move any Guest; a
/// Guest can move only itself, to an open Seat or back to spectating. Rows come from a row scene,
/// one per Guest.
/// </summary>
public sealed partial class LanRosterView : VBoxContainer
{
    [Export] private PackedScene _rowScene = null!;

    private readonly List<MatchDropdownRow> _rows = new();
    private readonly List<int> _rowNumbers = new();
    private SideId?[] _choices = [];

    /// <summary>Raised when the viewer picks a Seat (null: Spectate) for the Guest with that number.</summary>
    public event Action<int, SideId?>? SeatChosen;

    /// <summary>The row of Guest <paramref name="number"/>, or null when it isn't connected.</summary>
    public MatchDropdownRow? RowFor(int number)
    {
        int index = _rowNumbers.IndexOf(number);
        return index < 0 ? null : _rows[index];
    }

    /// <summary>
    /// Shows <paramref name="roster"/> with a choice of Spectate or each of the <paramref name="seatCount"/>
    /// Seats; only the Host (<paramref name="hostView"/>) or Guest <paramref name="localNumber"/> may pick.
    /// </summary>
    public void Display(IReadOnlyList<LanRosterEntry> roster, int seatCount, int localNumber, bool hostView)
    {
        ArgumentNullException.ThrowIfNull(roster);
        Visible = roster.Count > 0;
        while (_rows.Count < roster.Count)
        {
            MatchDropdownRow row = _rowScene.Instantiate<MatchDropdownRow>();
            AddChild(row);
            int index = _rows.Count;
            row.ItemChosen += picked => OnPicked(index, picked);
            _rows.Add(row);
            _rowNumbers.Add(0);
        }

        while (_rows.Count > roster.Count)
        {
            MatchDropdownRow last = _rows[^1];
            _rows.RemoveAt(_rows.Count - 1);
            _rowNumbers.RemoveAt(_rowNumbers.Count - 1);
            RemoveChild(last);
            last.QueueFree();
        }

        _choices = new SideId?[seatCount + 1];
        string[] names = new string[seatCount + 1];
        names[0] = "Spectate";
        for (int i = 0; i < seatCount; i++)
        {
            _choices[i + 1] = (SideId)i;
            names[i + 1] = $"{(SideId)i} Seat";
        }

        for (int i = 0; i < roster.Count; i++)
        {
            LanRosterEntry entry = roster[i];
            _rowNumbers[i] = entry.Number;
            MatchDropdownRow row = _rows[i];
            row.OptionName = entry.Number == localNumber ? $"Guest {entry.Number} (you)" : $"Guest {entry.Number}";
            row.SetItems(names);
            row.Select(Array.IndexOf(_choices, entry.Seat));
            row.SetReadOnly(!hostView && entry.Number != localNumber);
        }
    }

    private void OnPicked(int rowIndex, int choice)
    {
        if (rowIndex < _rowNumbers.Count && choice >= 0 && choice < _choices.Length)
        {
            SeatChosen?.Invoke(_rowNumbers[rowIndex], _choices[choice]);
        }
    }
}
