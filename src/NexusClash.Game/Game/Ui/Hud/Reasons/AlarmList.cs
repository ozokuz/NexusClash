using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>What keeps the player's buildings waiting, authored in alarm_list.tscn: at most five causes, the one that stops the most first. A click shows a building it stops, with the whole chain.</summary>
public sealed partial class AlarmList : VBoxContainer
{
    [Export] private UiButton[] _rows = [];

    /// <summary>How often it looks again while the match runs, so that it can be read.</summary>
    [Export] private float _refreshSeconds = 0.5f;

    private IReadOnlyList<Alarm> _alarms = [];
    private MatchController? _match;
    private float _untilRefresh;

    /// <summary>Raised with a building the clicked cause stops.</summary>
    public event Action<EntityId>? BuildingPicked;

    public IReadOnlyList<UiButton> Rows => [.. _rows.Where(row => row.Visible)];

    public void Bind(MatchController? match)
    {
        _match = match;
        Refresh();
    }

    public override void _Process(double delta)
    {
        _untilRefresh -= (float)delta;
        if (_untilRefresh <= 0f)
        {
            Refresh();
        }
    }

    /// <summary>Looks again now.</summary>
    public void Refresh()
    {
        _untilRefresh = _refreshSeconds;
        MatchView? view = _match != null && IsInstanceValid(_match) && !_match.HasMatchEnded ? _match.LastView : null;
        _alarms = view != null ? Alarm.Of(view) : [];
        for (int i = 0; i < _rows.Length; i++)
        {
            UiKit.SetActive(_rows[i], i < _alarms.Count);
            if (i < _alarms.Count)
            {
                _rows[i].Text = ReasonText.Of(_alarms[i], view!, _match!.Config);
            }
        }

        UiKit.SetActive(this, _alarms.Count > 0);
    }

    /// <summary>Connected to the rows, bound to their number.</summary>
    public void OnRowPressed(int index)
    {
        if (index < _alarms.Count)
        {
            BuildingPicked?.Invoke(_alarms[index].Stopped[0]);
        }
    }
}
