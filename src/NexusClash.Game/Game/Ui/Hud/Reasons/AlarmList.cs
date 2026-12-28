using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>What keeps the player's buildings waiting, authored in alarm_list.tscn, the content of a panel: at most five causes, the one that stops the most first, and below them deals that wait for the player. A click shows a building it stops, with the whole chain, or the deal.</summary>
public sealed partial class AlarmList : VBoxContainer
{
    [Export] private UiButton[] _rows = [];

    /// <summary>What it says while nothing waits.</summary>
    [Export] private Label _none = null!;

    /// <summary>How often it looks again while the match runs, so that it can be read.</summary>
    [Export] private float _refreshSeconds = 0.5f;

    private readonly List<(string Text, Action Picked)> _shown = [];
    private MatchController? _match;
    private float _untilRefresh;

    /// <summary>Raised with a building the clicked cause stops.</summary>
    public event Action<EntityId>? BuildingPicked;

    /// <summary>Raised with the other Side of a clicked deal.</summary>
    public event Action<SideId>? DealPicked;

    /// <summary>Whether the player's buildings can stand still in this match: where Goods lie in the building that needs them. A Spectator has none.</summary>
    public bool HasAlarms => _match != null && IsInstanceValid(_match) && _match is { ControlledSeat: not null, HasMatchEnded: false } && _match.Definitions?.ModeOrDefault(_match.Config.Mode).Supply != null;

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
        _shown.Clear();
        if (view != null)
        {
            List<(string Text, Action Picked)> deals = [.. DealsThatWait(view).Take(_rows.Length)];
            foreach (Alarm alarm in Alarm.Of(view).Take(_rows.Length - Math.Min(1, deals.Count)))
            {
                _shown.Add((ReasonText.Of(alarm, view, _match!.Config), () => BuildingPicked?.Invoke(alarm.Stopped[0])));
            }

            _shown.AddRange(deals);
        }

        for (int i = 0; i < _rows.Length; i++)
        {
            UiKit.SetActive(_rows[i], i < _shown.Count);
            if (i < _shown.Count)
            {
                _rows[i].Text = _shown[i].Text;
            }
        }

        UiKit.SetActive(_none, _shown.Count == 0);
    }

    private IEnumerable<(string Text, Action Picked)> DealsThatWait(MatchView view) => _match!.ControlledSeat is SideId own
        ? OffersText.WaitingFor(own, _match, view).Select<(DealView Deal, string What), (string, Action)>(waiting => (OffersText.Waits(waiting.Deal, waiting.What), () => DealPicked?.Invoke(waiting.Deal.Other))) : [];

    /// <summary>Connected to the rows, bound to their number.</summary>
    public void OnRowPressed(int index)
    {
        if (index < _shown.Count)
        {
            _shown[index].Picked();
        }
    }
}
