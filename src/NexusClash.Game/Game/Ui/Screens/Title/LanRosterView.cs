using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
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
    [Export] private PackedScene rowScene = null!;

    private readonly List<MatchDropdownRow> rows = new();
    private readonly List<int> rowNumbers = new();
    private SideId?[] choices = [];

    /// <summary>Raised when the viewer picks a Seat (null: Spectate) for the Guest with that number.</summary>
    public event Action<int, SideId?>? SeatChosen;

    /// <summary>The row of Guest <paramref name="number"/>, or null when it isn't connected.</summary>
    public MatchDropdownRow? RowFor(int number)
    {
        int index = rowNumbers.IndexOf(number);
        return index < 0 ? null : rows[index];
    }

    /// <summary>
    /// Shows <paramref name="roster"/> with a choice of Spectate or each of the <paramref name="seatCount"/>
    /// Seats; only the Host (<paramref name="hostView"/>) or Guest <paramref name="localNumber"/> may pick.
    /// </summary>
    public void Display(IReadOnlyList<LanRosterEntry> roster, int seatCount, int localNumber, bool hostView)
    {
        ArgumentNullException.ThrowIfNull(roster);
        Visible = roster.Count > 0;
        while (rows.Count < roster.Count)
        {
            MatchDropdownRow row = rowScene.Instantiate<MatchDropdownRow>();
            AddChild(row);
            int index = rows.Count;
            row.ItemChosen += picked => OnPicked(index, picked);
            rows.Add(row);
            rowNumbers.Add(0);
        }

        while (rows.Count > roster.Count)
        {
            MatchDropdownRow last = rows[^1];
            rows.RemoveAt(rows.Count - 1);
            rowNumbers.RemoveAt(rowNumbers.Count - 1);
            RemoveChild(last);
            last.QueueFree();
        }

        choices = new SideId?[seatCount + 1];
        string[] names = new string[seatCount + 1];
        names[0] = "Spectate";
        for (int i = 0; i < seatCount; i++)
        {
            choices[i + 1] = (SideId)i;
            names[i + 1] = $"{(SideId)i} Seat";
        }

        for (int i = 0; i < roster.Count; i++)
        {
            LanRosterEntry entry = roster[i];
            rowNumbers[i] = entry.Number;
            MatchDropdownRow row = rows[i];
            row.OptionName = entry.Number == localNumber ? $"Guest {entry.Number} (you)" : $"Guest {entry.Number}";
            row.SetItems(names);
            row.Select(Array.IndexOf(choices, entry.Seat));
            row.SetReadOnly(!hostView && entry.Number != localNumber);
        }
    }

    private void OnPicked(int rowIndex, int choice)
    {
        if (rowIndex < rowNumbers.Count && choice >= 0 && choice < choices.Length)
        {
            SeatChosen?.Invoke(rowNumbers[rowIndex], choices[choice]);
        }
    }
}
